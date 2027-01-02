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
        private static readonly PantallaAyuda VentaIndex = new("Venta", "Index");
        private static readonly PantallaAyuda VentaDetails = new("Venta", "Details");
        private static readonly PermisoAyuda VentasVer = new("ventas", "view");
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

        // Vistas de las anclas: el listado (y la ficha, que se abre desde él), los créditos y la mora.
        private static readonly string[] VistasListado = ["Views/Cliente/Index_tw.cshtml", "Views/Cliente/_ClientesResultados.cshtml"];
        private static readonly string[] VistasFicha = [.. VistasListado, "Views/Cliente/Details_tw.cshtml"];
        internal static readonly string[] VistasCredito =
            ["Views/Credito/Index_tw.cshtml", "Views/Credito/_PanelClientePartial.cshtml", "Views/Credito/Details_tw.cshtml"];
        private static readonly string[] VistasFichaMora = ["Views/Mora/ClientesMora.cshtml", "Views/Mora/FichaCliente.cshtml"];
        private static readonly string[] VistasDocumentos = ["Views/DocumentoCliente/_DocumentoFila.cshtml", "Views/DocumentoCliente/Index_tw.cshtml"];
        private const string SubPestanas = "Views/Shared/_ModuloSubTabsNav.cshtml";

        // Pasos que se repiten: abrir la ficha desde el listado, llegar al detalle de un crédito, abrir la ficha de mora y los documentos de
        // un cliente. Las pantallas de destino necesitan saber de qué cliente o crédito se trata, por eso los recorridos empiezan antes.
        // El buscador filtra mientras se escribe (erp-listado.js): el cliente buscado queda primero y es el que señala el paso siguiente.
        private static readonly PasoRecorrido BuscarCliente = new("#cliente-search-input", "Buscá al cliente",
            "Escribí una parte del nombre, el documento o el teléfono. La lista cambia mientras escribís; después seguí con «Siguiente».",
            AccionPaso.Completar);

        private static readonly PasoRecorrido AbrirFicha = new(Ancla("ver"), "Abrí la ficha",
            "Tocá «Ver» en la fila del cliente. Se abre su ficha.", AccionPaso.Tocar);

        // También los usa AyudaDocumentos: los documentos de una operación se imprimen y se firman en el detalle del crédito.
        internal static readonly PasoRecorrido[] HastaElCredito =
        [
            new("[data-credito-user-toggle]", "Abrí el cliente",
                "Tocá la tarjeta del cliente para ver sus créditos. Si no está a la vista, cerrá el recorrido y escribí su nombre en la búsqueda.",
                AccionPaso.Tocar),
            new("[data-credito-credit-toggle]", "Abrí el crédito", "Tocá el crédito para ver sus cuotas.", AccionPaso.Tocar),
            new(Ancla("credito-detalle"), "El detalle del crédito", "Tocá «Ver detalle del crédito».", AccionPaso.Tocar)
        ];

        private static readonly PasoRecorrido AbrirFichaMora = new("[data-mora-accion=\"ver-ficha\"]", "Abrí la ficha",
            "Tocá «Ver ficha» en el cliente. Si no está a la vista, cerrá el recorrido y buscalo con los filtros.", AccionPaso.Tocar);

        private static readonly PasoRecorrido AcuerdosDePago = new("[data-mora-ficha-acuerdos]", "Acuerdos de pago",
            "Cada acuerdo del cliente, con su estado, su calendario y lo que falta pagar.", Pantalla: FichaMora);

        // El botón y no la fila (que también abre la ventana): en el celular la fila es una tarjeta más alta que la pantalla y el globo
        // tapaba «Ver documentos».
        private static readonly PasoRecorrido VerDocumentos = new(Ancla("documentos-abrir"), "Abrí sus documentos",
            "Tocá «Ver documentos» en el cliente. Se abre una ventana con todos sus documentos.", AccionPaso.Tocar);

        private static readonly PasoRecorrido MarcarCliente = new("[data-cliente-marca]", "Marcá al cliente",
            "Tocá la casilla del cliente. Podés marcar varios, también en otras páginas o búsquedas: la marca se conserva.", AccionPaso.Tocar);

        private static readonly PasoRecorrido MarcarOtros = new("#clientes-body", "Marcá los demás",
            "Marcá los otros clientes que quieras y seguí con «Siguiente». Después podés marcar también en otras páginas o búsquedas.",
            AccionPaso.Completar);

        private static readonly PasoRecorrido BarraMarcados = new("[data-cliente-marcados]", "Los marcados",
            "Abajo aparece una barra con cuántos clientes marcaste y lo que podés hacer con ellos.");

        // Ninguno empieza en una pantalla que necesita saber de qué cliente o crédito se trata: arrancan en el listado de su pestaña.
        // El alta y la modificación usan el panel de modal-form-base.js, que durante un recorrido no se cierra con Esc ni retiene Tab; las
        // ventanas propias de la ficha, de Créditos y de Documentación miran html[data-erp-recorrido] para no cerrarse con Esc.
        // Lo que no se deshace (bajas, cancelar, anular, aplicar) acompaña hasta el botón final y no lo toca.
        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            // ── Clientes ──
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
                ],
                PermisosTarea: [ClientesCrear]),
            new("clientes-buscar-ficha", "Buscar un cliente y leer su ficha", Introduccion, ClienteIndex, [ClientesVer], VistasFicha,
                [
                    new("#cliente-search-input", "Buscá al cliente",
                        "Escribí una parte del nombre, el documento o el teléfono. La lista cambia mientras escribís.", AccionPaso.Completar),
                    new(Ancla("filtros"), "Más filtros",
                        "«Más filtros» muestra también los inactivos, filtra por tipo de documento y cambia cuántos clientes ves por página."),
                    new(Ancla("ver"), "Abrí la ficha", "Tocá «Ver» en la fila del cliente. También podés tocar su nombre.", AccionPaso.Tocar),
                    new(Ancla("ficha-resumen"), "Lo principal",
                        "Arriba ves el «Crédito disponible», el «Estado de aptitud», sus documentos y la «Situación BCRA».", Pantalla: ClienteDetails),
                    new(Ancla("ficha-pestanas"), "Las pestañas",
                        "«Resumen», «Crédito», «Documentación» y «Datos» ordenan el resto de la ficha. Tocá la que necesites y seguí con «Siguiente».",
                        AccionPaso.Completar, Pantalla: ClienteDetails),
                    new("[data-action=\"print\"]", "Imprimir", "«Imprimir» saca la ficha en papel. El recorrido termina acá.", Pantalla: ClienteDetails)
                ],
                Requisito: new("al menos un cliente cargado", "clientes-alta")),
            new("clientes-modificar", "Modificar los datos de un cliente", Introduccion, ClienteIndex, [ClientesVer],
                ["Views/Cliente/Index_tw.cshtml", "Views/Cliente/_ClientesResultados.cshtml", "Views/Cliente/_ClienteFormPartial.cshtml",
                 "Views/Cliente/_ClienteFormCampos.cshtml"],
                [
                    BuscarCliente,
                    new(Ancla("editar"), "Editar", "Tocá «Editar» en la fila del cliente. Se abre un panel con sus datos.", AccionPaso.Tocar),
                    new("#form-tabs", "Las pestañas",
                        "Tocá la pestaña del dato que querés cambiar, por ejemplo «Contacto» para el teléfono. Podés ir y volver entre ellas.",
                        AccionPaso.Completar),
                    new(Ancla("guardar-cambios"), "Guardar",
                        "Cuando termines, tocá «Guardar cambios». El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [ClientesEditar],
                Requisito: new("al menos un cliente cargado", "clientes-alta")),
            new("clientes-recalcular-aptitud", "Recalcular la aptitud", Introduccion, ClienteIndex, [ClientesVer], VistasFicha,
                [
                    BuscarCliente,
                    AbrirFicha,
                    new(Ancla("aptitud"), "El aviso de aptitud",
                        "Dice si el cliente puede operar a crédito y por qué. Aparece cuando hay algo para revisar.", Pantalla: ClienteDetails),
                    new(Ancla("recalcular-aptitud"), "Recalcular",
                        "Después de cargar un documento o corregir un dato, tocá «Recalcular aptitud». El recorrido termina acá: recalculás vos.",
                        Pantalla: ClienteDetails)
                ],
                PermisosTarea: [ClientesEditar],
                Requisito: new("un cliente con algo para revisar en su aptitud", "clientes-alta")),
            new("clientes-actualizar-bcra", "Actualizar la situación BCRA", Introduccion, ClienteIndex, [ClientesVer], VistasFicha,
                [
                    BuscarCliente,
                    AbrirFicha,
                    new("#bcra-panel", "Situación BCRA",
                        "La última consulta: la situación crediticia, el período informado y cuándo se consultó.", Pantalla: ClienteDetails),
                    new("#bcra-btn", "Actualizar",
                        "Tocá «Actualizar BCRA» para consultarla de nuevo. Aparece solo si el cliente tiene el CUIL cargado. El recorrido termina acá: consultás vos.",
                        Pantalla: ClienteDetails)
                ],
                PermisosTarea: [ClientesBcra],
                Requisito: new("un cliente con el CUIL cargado", "clientes-alta")),
            new("clientes-puntaje-manual", "Asignar un puntaje manual", Introduccion, ClienteIndex, [ClientesVer], VistasFicha,
                [
                    BuscarCliente,
                    AbrirFicha,
                    new("#tab-credito", "Crédito", "Tocá la pestaña «Crédito».", AccionPaso.Tocar, Pantalla: ClienteDetails),
                    new("[data-cliente-open-nivel-manual]", "Asignar puntaje", "Tocá «Asignar puntaje manual». Se abre una ventana.",
                        AccionPaso.Tocar, Pantalla: ClienteDetails),
                    new("#nivelCreditoManual", "Puntaje", "Elegí el «Puntaje crediticio manual». Debajo ves cómo queda el límite.",
                        AccionPaso.Completar, Pantalla: ClienteDetails),
                    new("#nivelManualMotivo", "Motivo", "Escribí por qué asignás este puntaje. Es obligatorio.", AccionPaso.Completar,
                        Pantalla: ClienteDetails),
                    new(Ancla("puntaje-guardar"), "Guardar",
                        "Tocá «Guardar puntaje». Reemplaza al cálculo automático hasta que lo quites. El recorrido termina acá: guardás vos.",
                        Pantalla: ClienteDetails)
                ],
                PermisosTarea: [ClientesLimites],
                Requisito: new("al menos un cliente cargado", "clientes-alta")),
            new("clientes-asignar-garante", "Asignar un garante", Introduccion, ClienteIndex, [ClientesVer], VistasFicha,
                [
                    BuscarCliente,
                    AbrirFicha,
                    new("[data-garante-asignar]", "Asignar garante",
                        "En la tarjeta «Garante», tocá «Asignar garante». Se abre una ventana.", AccionPaso.Tocar, Pantalla: ClienteDetails),
                    new("#garanteBuscador", "Buscá al garante",
                        "Escribí el apellido, el nombre o el DNI y elegí a la persona de la lista. Tiene que estar cargada como cliente.",
                        AccionPaso.Completar, Pantalla: ClienteDetails),
                    new("#garanteObservacion", "Observación", "Si querés, anotá un motivo o una nota.", AccionPaso.Completar,
                        Pantalla: ClienteDetails),
                    new("#garanteConfirmar", "Confirmar",
                        "Tocá «Confirmar»: se habilita cuando elegiste a alguien. El recorrido termina acá: confirmás vos.", Pantalla: ClienteDetails)
                ],
                PermisosTarea: [ClientesEditar],
                Requisito: new("al menos dos clientes cargados, el cliente y su garante", "clientes-alta")),
            new("clientes-limites-puntaje", "Cambiar los límites por puntaje", Introduccion, ClienteIndex, [ClientesVer],
                [.. VistasListado, "Views/Cliente/_LimitesPorPuntajeModal_tw.cshtml"],
                [
                    new(Ancla("herramientas"), "Más herramientas", "Tocá el botón de los tres puntos, arriba de la lista.", AccionPaso.Tocar),
                    new("[data-cliente-open-limites]", "Límites por puntaje", "Tocá «Límites por puntaje». Se abre una ventana.", AccionPaso.Tocar),
                    new("#formLimites", "Los límites",
                        "Cada puntaje, del 0 al 5, tiene el monto máximo de crédito. Cambiá los que necesites: vale para todos los clientes.",
                        AccionPaso.Completar),
                    new("#btnGuardarLimites", "Guardar", "Tocá «Guardar configuración». El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [ClientesLimites]),
            new("clientes-referencia-agregar", "Agregar una referencia", Introduccion, ClienteIndex, [ClientesVer], VistasFicha,
                [
                    BuscarCliente,
                    AbrirFicha,
                    new("#tab-datos", "Datos", "Tocá la pestaña «Datos». Las referencias están en la tarjeta «Referencias».", AccionPaso.Tocar,
                        Pantalla: ClienteDetails),
                    new("[data-ref-agregar]", "Agregar referencia", "Tocá «Agregar referencia». Se abre una ventana.", AccionPaso.Tocar,
                        Pantalla: ClienteDetails),
                    new("#refTipo", "Tipo", "Elegí si es «Personal», «Laboral» o «Comercial».", AccionPaso.Completar, Pantalla: ClienteDetails),
                    new("#refNombre", "Nombre y teléfono",
                        "Escribí el «Nombre y apellido» y el «Teléfono», que son obligatorios. La relación, el email y las observaciones son opcionales.",
                        AccionPaso.Completar, Pantalla: ClienteDetails),
                    new("#refGuardar", "Guardar", "Tocá «Guardar». El recorrido termina acá: guardás vos.", Pantalla: ClienteDetails)
                ],
                PermisosTarea: [ClientesEditar],
                Requisito: new("al menos un cliente cargado", "clientes-alta")),
            new("clientes-referencia-verificar", "Registrar la verificación de una referencia", Introduccion, ClienteIndex, [ClientesVer],
                [.. VistasFicha, "Views/ClienteReferencia/_ClienteReferenciasLista.cshtml"],
                [
                    BuscarCliente,
                    AbrirFicha,
                    new("#tab-datos", "Datos", "Tocá la pestaña «Datos». Las referencias están en la tarjeta «Referencias».", AccionPaso.Tocar,
                        Pantalla: ClienteDetails),
                    new("[data-ref-verificar]", "Registrar verificación",
                        "Cuando llamaste a la referencia, tocá «Registrar verificación» (el ícono de la lista con la marca) en su fila.",
                        AccionPaso.Tocar, Pantalla: ClienteDetails),
                    new("#refVerifEstado", "Resultado", "Elegí «Verificada», «No localizada» o «Rechazada».", AccionPaso.Completar,
                        Pantalla: ClienteDetails),
                    new("#refVerifObs", "Observaciones", "Anotá lo que pasó en el llamado.", AccionPaso.Completar, Pantalla: ClienteDetails),
                    new("#refVerifGuardar", "Guardar", "Tocá «Guardar». El recorrido termina acá: guardás vos.", Pantalla: ClienteDetails)
                ],
                PermisosTarea: [ClientesEditar],
                Requisito: new("un cliente con una referencia cargada", "clientes-referencia-agregar")),
            new("clientes-referencia-baja", "Dar de baja una referencia", Introduccion, ClienteIndex, [ClientesVer],
                [.. VistasFicha, "Views/ClienteReferencia/_ClienteReferenciasLista.cshtml"],
                [
                    BuscarCliente,
                    AbrirFicha,
                    new("#tab-datos", "Datos", "Tocá la pestaña «Datos». Las referencias están en la tarjeta «Referencias».", AccionPaso.Tocar,
                        Pantalla: ClienteDetails),
                    new("[data-ref-baja]", "Dar de baja", "Tocá el tacho en la fila de la referencia. Se abre una confirmación.", AccionPaso.Tocar,
                        Pantalla: ClienteDetails),
                    new("#refBajaConfirmar", "Confirmar",
                        "Tocá «Dar de baja» para sacarla de la ficha. No se deshace desde la pantalla, aunque el registro se conserva. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: ClienteDetails)
                ],
                PermisosTarea: [ClientesEditar],
                Requisito: new("un cliente con una referencia cargada", "clientes-referencia-agregar")),
            new("clientes-marcados-exportar", "Exportar los clientes marcados", Introduccion, ClienteIndex, [ClientesVer], VistasListado,
                [
                    MarcarCliente,
                    MarcarOtros,
                    BarraMarcados,
                    new(Ancla("marcados-exportar"), "Exportar",
                        "Tocá «Excel» o «CSV» para bajar los clientes marcados en una planilla. El recorrido termina acá.")
                ],
                PermisosTarea: [ClientesExportar],
                Requisito: new("al menos un cliente cargado", "clientes-alta")),
            new("clientes-marcados-desactivar", "Desactivar los clientes marcados", Introduccion, ClienteIndex, [ClientesVer], VistasListado,
                [
                    MarcarCliente,
                    MarcarOtros,
                    BarraMarcados,
                    new("[data-cliente-marcados-accion=\"desactivar\"]", "Desactivar",
                        "Tocá «Desactivar» y confirmá. Dejan de verse en el listado y no se les puede vender; se reactivan cuando quieras. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ClientesEditar],
                Requisito: new("al menos un cliente cargado", "clientes-alta")),
            // Los inactivos se ven eligiéndolos en «Más filtros», que se aplica con un botón: durante el recorrido no se envía nada, así que el
            // último paso señala la barra (con inactivos marcados, ahí aparece «Reactivar»).
            new("clientes-marcados-reactivar", "Reactivar los clientes marcados", Introduccion, ClienteIndex, [ClientesVer], VistasListado,
                [
                    new(Ancla("filtros"), "Mostrar los inactivos",
                        "Los inactivos no están en la lista. Si todavía no los ves, cerrá el recorrido, abrí «Más filtros», elegí «Inactivos» en «Mostrar» y tocá «Aplicar filtros»."),
                    MarcarCliente,
                    new("[data-cliente-marcados]", "Reactivar",
                        "Con clientes inactivos marcados, en la barra aparece «Reactivar». Tocalo y confirmá: vuelven a verse y se les puede vender. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ClientesEditar],
                Requisito: new("al menos un cliente inactivo", "clientes-marcados-desactivar")),
            // La barra de marcados aparece con exportar, modificar o dar de baja (uno u otro): sin permisos de tarea, los pone el coordinador.
            new("clientes-marcados-quitar", "Quitar las marcas", Introduccion, ClienteIndex, [ClientesVer], VistasListado,
                [
                    MarcarCliente,
                    new("[data-cliente-marcados-quitar]", "Quitar marcas",
                        "Si te equivocaste, «Quitar marcas» desmarca a todos. No cambia nada de los clientes. El recorrido termina acá.")
                ],
                Requisito: new("al menos un cliente cargado", "clientes-alta")),
            new("clientes-marcados-baja", "Dar de baja los clientes marcados", Introduccion, ClienteIndex, [ClientesVer], VistasListado,
                [
                    MarcarCliente,
                    MarcarOtros,
                    BarraMarcados,
                    new("[data-cliente-marcados-accion=\"baja\"]", "Dar de baja",
                        "Tocá «Dar de baja» y confirmá. No se puede deshacer: dejan de aparecer, también entre los inactivos, y se conserva su historial. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ClientesEliminar],
                Requisito: new("al menos un cliente cargado", "clientes-alta")),
            new("clientes-baja", "Dar de baja un cliente", Introduccion, ClienteIndex, [ClientesVer],
                [.. VistasListado, "Views/Cliente/Delete_tw.cshtml"],
                [
                    BuscarCliente,
                    new(Ancla("mas"), "Abrí sus opciones", "Tocá «Más» en la fila del cliente.", AccionPaso.Tocar),
                    new(Ancla("baja"), "Dar de baja cliente",
                        "Tocá «Dar de baja cliente». También está en la ficha, en la pestaña «Datos», dentro de «Zona sensible».", AccionPaso.Tocar),
                    new(Ancla("baja-deuda"), "Créditos y deuda",
                        "Revisá sus créditos y lo que debe. Si tiene créditos activos o deuda, la baja no se puede hacer y el aviso dice por qué.",
                        Pantalla: ClienteDelete),
                    new("#confirm-delete", "Confirmá", "Marcá la casilla de confirmación, con el nombre del cliente.", AccionPaso.Completar,
                        Pantalla: ClienteDelete),
                    new(Ancla("baja-confirmar"), "Dar de baja",
                        "Tocá «Dar de baja al cliente». No se puede deshacer: deja de aparecer en el listado, también entre los inactivos. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: ClienteDelete)
                ],
                PermisosTarea: [ClientesEliminar],
                Requisito: new("al menos un cliente cargado", "clientes-alta")),

            // ── Créditos ──
            new("clientes-creditos-consultar", "Consultar la cartera de créditos", Introduccion, CreditoIndex, [CreditosVer], VistasCredito,
                [
                    new("#filterForm", "Buscar y filtrar",
                        "Arriba escribís el cliente, el documento o el número de crédito y la lista cambia mientras escribís. En «Más filtros», el estado, las fechas y el monto."),
                    new("[data-credito-tab=\"moras\"]", "En mora", "Tocá «En mora» para ver solo las cuotas vencidas.", AccionPaso.Tocar),
                    new("#tab-moras", "Las cuotas vencidas",
                        "Por cliente, sus créditos con cuotas vencidas y cuánto deben. «Registrar pago» te lleva a cobrarlas."),
                    new("[data-credito-tab=\"creditos\"]", "Cartera", "Tocá «Cartera» para volver a todos los créditos.", AccionPaso.Tocar),
                    new("[data-credito-user-toggle]", "Un cliente",
                        "Tocá la tarjeta de un cliente para ver sus créditos, con el saldo y las cuotas vencidas.", AccionPaso.Tocar),
                    new("[data-credito-credit-toggle]", "Sus cuotas", "Tocá un crédito para ver sus cuotas.", AccionPaso.Tocar),
                    new(Ancla("credito-detalle"), "El detalle",
                        "«Ver detalle del crédito» abre el crédito completo, con el plan de cuotas y «Imprimir». El recorrido termina acá.")
                ],
                Requisito: new("al menos una venta con crédito personal ya confirmada", "venta-credito")),
            new("clientes-pagar-cuota", "Pagar una cuota", Introduccion, CreditoIndex, [CreditosVer],
                [.. VistasCredito, "Views/Credito/PagarCuota_tw.cshtml"],
                [
                    .. HastaElCredito,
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
                ],
                PermisosTarea: [CuotasPagar],
                Requisito: new("un cliente con un crédito con cuotas por pagar", "venta-credito")),
            new("clientes-adelantar-cuota", "Adelantar una cuota", Introduccion, CreditoIndex, [CreditosVer],
                [.. VistasCredito, "Views/Credito/AdelantarCuota_tw.cshtml"],
                [
                    .. HastaElCredito,
                    new(Ancla("adelantar"), "Adelantar", "Tocá «Adelantar». Se adelanta la última cuota pendiente del plan.", AccionPaso.Tocar,
                        Pantalla: CreditoDetails),
                    new("[data-adelanto-datos]", "La cuota", "Acá ves qué cuota se adelanta y cuánto hay que cobrar.", Pantalla: AdelantarCuota),
                    new("[data-adelanto-medio]", "Medio de pago", "Elegí cómo paga el cliente. Abajo se actualiza la vista previa.",
                        AccionPaso.Completar, Pantalla: AdelantarCuota),
                    new("[data-adelanto-confirmar]", "Registrar",
                        "Revisá la vista previa y tocá «Registrar adelanto». Hace falta una caja abierta. El recorrido termina acá: registrás vos.",
                        Pantalla: AdelantarCuota)
                ],
                PermisosTarea: [CuotasPagar],
                Requisito: new("un cliente con un crédito con cuotas por pagar", "venta-credito")),
            new("clientes-pagar-varias-cuotas", "Pagar varias cuotas juntas", Introduccion, CreditoIndex, [CreditosVer], VistasCredito,
                [
                    HastaElCredito[0],
                    HastaElCredito[1],
                    new("[data-credito-cuota-selector]", "Elegí las cuotas",
                        "Marcá la casilla de cada cuota que paga el cliente. Pueden ser de varios créditos suyos.", AccionPaso.Completar),
                    new("[data-credito-pago-resumen]", "El resumen", "Abajo ves cuántas cuotas elegiste, el subtotal, la mora y el total a cobrar."),
                    new("[data-credito-medio-pago]", "Medio de pago", "Elegí cómo paga. El total suma el recargo o el descuento del medio.",
                        AccionPaso.Completar),
                    new("[data-credito-registrar-pago-multiple]", "Registrar",
                        "Tocá «Registrar pago». Hace falta una caja abierta. El recorrido termina acá: registrás vos.")
                ],
                PermisosTarea: [CuotasPagar],
                Requisito: new("un cliente con un crédito con cuotas por pagar", "venta-credito")),
            new("clientes-punitorio-aplicar", "Aplicar un punitorio", Introduccion, CreditoIndex, [CreditosVer],
                [.. VistasCredito, "Views/Credito/_PunitorioCuotaDetallePartial.cshtml"],
                [
                    .. HastaElCredito,
                    new("[data-punitorio-toggle]", "Consultar",
                        "En «Plan de cuotas», tocá «Consultar» en la cuota atrasada. Abajo se abre su detalle.", AccionPaso.Tocar,
                        Pantalla: CreditoDetails),
                    new("[data-punitorio-operation=\"aplicar\"]", "Aplicar",
                        "Revisá el punitorio calculado al día, escribí el «Motivo de la aplicación» y tocá «Confirmar aplicación». El importe definitivo se calcula al confirmar. El recorrido termina acá: confirmás vos.",
                        AccionPaso.Completar, Pantalla: CreditoDetails)
                ],
                PermisosTarea: [PunitorioAplicar],
                Requisito: new("un cliente con un crédito con una cuota atrasada")),
            new("clientes-punitorio-anular", "Anular un punitorio", Introduccion, CreditoIndex, [CreditosVer],
                [.. VistasCredito, "Views/Credito/_PunitorioCuotaDetallePartial.cshtml"],
                [
                    .. HastaElCredito,
                    new("[data-punitorio-toggle]", "Consultar",
                        "En «Plan de cuotas», tocá «Consultar» en la cuota del punitorio. Abajo se abre su detalle.", AccionPaso.Tocar,
                        Pantalla: CreditoDetails),
                    new("[data-punitorio-operation=\"anular\"]", "Anular",
                        "En «Anular aplicación», escribí el «Motivo de la anulación» y tocá «Confirmar anulación». La aplicación queda anulada y se conserva en el historial. El recorrido termina acá: confirmás vos.",
                        AccionPaso.Completar, Pantalla: CreditoDetails)
                ],
                PermisosTarea: [PunitorioAnular],
                Requisito: new("un crédito con un punitorio aplicado", "clientes-punitorio-aplicar")),
            new("clientes-credito-aprobar", "Aprobar un crédito", Introduccion, CreditoIndex, [CreditosVer], VistasCredito,
                [
                    .. HastaElCredito,
                    new("[data-credito-header-actions]", "Las acciones del crédito",
                        "Arriba a la derecha están las acciones del crédito. «Aprobar» y «Rechazar» aparecen solo si está Solicitado.",
                        Pantalla: CreditoDetails),
                    new("#btn-aprobar", "Aprobar",
                        "Tocá «Aprobar». Se abre una confirmación.", AccionPaso.Tocar,
                        Pantalla: CreditoDetails),
                    new(Ancla("credito-aprobar-confirmar"), "Confirmar",
                        "Se genera el plan de cuotas y el crédito pasa a activo. Tocá «Aprobar» para confirmar. El recorrido termina acá: confirmás vos.",
                        Pantalla: CreditoDetails)
                ],
                PermisosTarea: [CreditosAprobar],
                Requisito: new("un crédito en estado Solicitado")),
            new("clientes-credito-rechazar", "Rechazar un crédito", Introduccion, CreditoIndex, [CreditosVer], VistasCredito,
                [
                    .. HastaElCredito,
                    new("[data-credito-header-actions]", "Las acciones del crédito",
                        "Arriba a la derecha están las acciones del crédito. «Aprobar» y «Rechazar» aparecen solo si está Solicitado.",
                        Pantalla: CreditoDetails),
                    new("#btn-rechazar", "Rechazar",
                        "Tocá «Rechazar». Se abre una ventana.", AccionPaso.Tocar,
                        Pantalla: CreditoDetails),
                    new("#credito-rechazar-motivo", "Motivo", "Escribí el «Motivo del rechazo». Es obligatorio.", AccionPaso.Completar,
                        Pantalla: CreditoDetails),
                    new(Ancla("credito-rechazar-confirmar"), "Confirmar",
                        "Tocá «Rechazar» para confirmar: el crédito queda rechazado. El recorrido termina acá: confirmás vos.", Pantalla: CreditoDetails)
                ],
                PermisosTarea: [CreditosAprobar],
                Requisito: new("un crédito en estado Solicitado")),
            new("clientes-credito-cancelar", "Cancelar un crédito", Introduccion, CreditoIndex, [CreditosVer], VistasCredito,
                [
                    .. HastaElCredito,
                    new("#btn-cancelar", "Cancelar crédito",
                        "En «Zona sensible», tocá «Cancelar crédito». Se abre una ventana.", AccionPaso.Tocar, Pantalla: CreditoDetails),
                    new("#credito-cancelar-motivo", "Motivo", "Escribí el «Motivo de cancelación». Es obligatorio.", AccionPaso.Completar,
                        Pantalla: CreditoDetails),
                    new(Ancla("credito-cancelar-confirmar"), "Confirmar",
                        "Tocá «Confirmar cancelación»: se anulan las cuotas pendientes y no se deshace; el historial se conserva. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: CreditoDetails)
                ],
                PermisosTarea: [CreditosAprobar],
                Requisito: new("un cliente con un crédito vigente", "venta-credito")),

            // ── Cobranza y mora ──
            new("clientes-mora-seguir", "Seguir la mora", Introduccion, MoraIndex, [CobranzasMora, MoraVer],
                ["Views/Mora/Index.cshtml", "Views/Mora/ClientesMora.cshtml", SubPestanas],
                [
                    new("[data-mora-kpis]", "Los números", "Cuántos clientes están en mora, cuánto deben y cómo se reparten por prioridad."),
                    new("[data-mora-alertas]", "Alertas activas",
                        "Las alertas más urgentes con su cliente. «Ver ficha» abre lo que debe y su historial de gestiones."),
                    new("[data-ayuda-ancla=\"modulo-vistas\"]", "Las vistas",
                        "Tocá «Clientes en mora». «Alertas» las muestra una por una y «Registro de procesos», cada vez que corrió el proceso.",
                        AccionPaso.Tocar),
                    new("[data-mora-filtros]", "Filtrar",
                        "Buscás por cliente y filtrás por prioridad, estado de la gestión, días de atraso o monto vencido.", Pantalla: ClientesMora),
                    new("[data-mora-clientes-listado]", "Los clientes",
                        "Cada cliente con su deuda vencida, sus días de atraso y su última gestión. «Ver ficha» abre su ficha de mora. El recorrido termina acá.",
                        Pantalla: ClientesMora)
                ]),
            // Empieza en el registro de procesos: de ahí se va al panel, donde está el botón (un recorrido que solo mira sería el de la pantalla).
            new("clientes-mora-ejecutar-proceso", "Ejecutar el proceso de mora", Introduccion, MoraLogs, [CobranzasMora, MoraVer],
                ["Views/Mora/Logs.cshtml", "Views/Mora/Index.cshtml", SubPestanas],
                [
                    new("[data-mora-historial]", "Las ejecuciones",
                        "El proceso de mora corre solo. Acá ves cada vez que corrió, cuándo y cómo terminó."),
                    new("[data-ayuda-ancla=\"modulo-vistas\"]", "El panel", "Tocá «Panel».", AccionPaso.Tocar),
                    new(Ancla("mora-ejecutar"), "Ejecutar ahora",
                        "Si necesitás las alertas al día ya mismo, tocá «Ejecutar proceso ahora» y confirmá. Revisa las cuotas vencidas de todos los clientes y no registra ningún cobro. El recorrido termina acá: lo ejecutás vos.",
                        Pantalla: MoraIndex)
                ],
                PermisosTarea: [MoraGestionar]),
            new("clientes-mora-alerta-leida", "Marcar una alerta como leída", Introduccion, MoraAlertas, [CobranzasMora, MoraVer],
                ["Views/Mora/Alertas.cshtml"],
                [
                    new("[data-mora-alertas-listado]", "La alerta",
                        "Buscá en la lista la alerta que ya viste. Si son muchas, filtralas arriba por cliente cuando termines el recorrido.",
                        AccionPaso.Completar),
                    new("[data-mora-accion=\"marcar-leida\"]", "Marcar leída",
                        "Tocá «Marcar leída» en su fila: queda como vista, sin resolverla. El recorrido termina acá: la marcás vos.")
                ],
                PermisosTarea: [MoraGestionar],
                Requisito: new("una alerta de mora sin leer")),
            new("clientes-mora-alerta-resolver", "Resolver una alerta", Introduccion, MoraAlertas, [CobranzasMora, MoraVer],
                ["Views/Mora/Alertas.cshtml"],
                [
                    new("[data-mora-alertas-listado]", "La alerta",
                        "Buscá en la lista la alerta del cliente que ya se puso al día. Si son muchas, filtralas arriba por cliente cuando termines el recorrido.",
                        AccionPaso.Completar),
                    new("[data-mora-accion=\"resolver\"]", "Resolver",
                        "Tocá «Resolver» y confirmá: la alerta deja de estar activa. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [MoraGestionar],
                Requisito: new("una alerta de mora sin resolver")),
            new("clientes-mora-promesa", "Registrar una promesa de pago", Introduccion, ClientesMora, [CobranzasMora, MoraVer], VistasFichaMora,
                [
                    new("[data-mora-accion=\"ver-ficha\"]", "Abrí la ficha",
                        "Tocá «Ver ficha» en el cliente con el que hablaste.", AccionPaso.Tocar),
                    new("[data-mora-gestion=\"promesa\"]", "Registrar promesa",
                        "En «Registrar gestión», tocá «Registrar promesa». Si hay más de una alerta, elegí la que corresponde.",
                        AccionPaso.Tocar, Pantalla: FichaMora),
                    new("#pr-fecha", "Fecha prometida", "Elegí el día en que el cliente prometió pagar.", AccionPaso.Completar, Pantalla: FichaMora),
                    new("#pr-monto", "Monto prometido", "Escribí cuánto prometió. Viene propuesto el total de la deuda.",
                        AccionPaso.Completar, Pantalla: FichaMora),
                    new("#pr-obs", "Observaciones", "Contá lo que acordaron. Son obligatorias.", AccionPaso.Completar, Pantalla: FichaMora),
                    new(Ancla("promesa-guardar"), "Guardar",
                        "Cuando esté todo, tocá «Guardar promesa». El recorrido termina acá: guardás vos.", Pantalla: FichaMora)
                ],
                PermisosTarea: [MoraGestionar],
                Requisito: new("un cliente en mora")),
            new("clientes-mora-contacto", "Registrar un contacto", Introduccion, ClientesMora, [CobranzasMora, MoraVer], VistasFichaMora,
                [
                    new("[data-mora-accion=\"ver-ficha\"]", "Abrí la ficha",
                        "Tocá «Ver ficha» en el cliente con el que hablaste.", AccionPaso.Tocar),
                    new("[data-mora-gestion=\"contacto\"]", "Registrar contacto",
                        "En «Registrar gestión», tocá «Registrar contacto». Si hay más de una alerta, elegí la que corresponde.",
                        AccionPaso.Tocar, Pantalla: FichaMora),
                    new("#ct-tipo", "Medio", "Elegí cómo fue el contacto, por ejemplo un llamado.", AccionPaso.Completar, Pantalla: FichaMora),
                    new("#ct-resultado", "Resultado",
                        "Elegí qué pasó. Si dejó un compromiso, las observaciones son obligatorias.", AccionPaso.Completar, Pantalla: FichaMora),
                    new("#ct-obs", "Observaciones", "Contá lo que hablaron.", AccionPaso.Completar, Pantalla: FichaMora),
                    new("#ct-prox", "Próximo contacto", "Si quedaron en hablar de nuevo, poné la fecha. Es opcional.", AccionPaso.Completar,
                        Pantalla: FichaMora),
                    new(Ancla("contacto-guardar"), "Guardar", "Tocá «Guardar contacto». El recorrido termina acá: guardás vos.", Pantalla: FichaMora)
                ],
                PermisosTarea: [MoraGestionar],
                Requisito: new("un cliente en mora")),
            new("clientes-mora-acuerdo", "Crear un acuerdo de pago", Introduccion, ClientesMora, [CobranzasMora, MoraVer], VistasFichaMora,
                [
                    AbrirFichaMora,
                    new("[data-mora-gestion=\"acuerdo\"]", "Crear acuerdo",
                        "En «Registrar gestión», tocá «Crear acuerdo». Arriba ves la deuda que se puede financiar.", AccionPaso.Tocar,
                        Pantalla: FichaMora),
                    new("#ac-credito", "Crédito", "Elegí el crédito que entra en el acuerdo.", AccionPaso.Completar, Pantalla: FichaMora),
                    new("#ac-entrega", "Entrega inicial", "Escribí cuánto paga al empezar. Puede ser 0.", AccionPaso.Completar, Pantalla: FichaMora),
                    new("#ac-cuotas", "Cuotas", "Escribí la «Cantidad de cuotas» y elegí la «Fecha de la primera cuota».", AccionPaso.Completar,
                        Pantalla: FichaMora),
                    new("#ac-obs", "Observaciones", "Contá lo que acordaron. Son obligatorias.", AccionPaso.Completar, Pantalla: FichaMora),
                    new(Ancla("acuerdo-crear"), "Crear",
                        "Tocá «Crear acuerdo». Queda en borrador hasta que lo actives. El recorrido termina acá: lo creás vos.", Pantalla: FichaMora)
                ],
                PermisosTarea: [MoraGestionar],
                Requisito: new("un cliente en mora")),
            new("clientes-mora-acuerdo-activar", "Activar un acuerdo de pago", Introduccion, ClientesMora, [CobranzasMora, MoraVer],
                VistasFichaMora,
                [
                    AbrirFichaMora,
                    AcuerdosDePago,
                    new("[data-mora-acuerdo-activar]", "Activar",
                        "En el acuerdo en borrador, tocá «Activar» y confirmá. La deuda queda fijada en el acuerdo y no vuelve a borrador. El recorrido termina acá: lo activás vos.",
                        Pantalla: FichaMora)
                ],
                PermisosTarea: [MoraGestionar],
                Requisito: new("un cliente en mora con un acuerdo de pago en borrador", "clientes-mora-acuerdo")),
            new("clientes-mora-acuerdo-incumplido", "Marcar un acuerdo incumplido", Introduccion, ClientesMora, [CobranzasMora, MoraVer],
                VistasFichaMora,
                [
                    AbrirFichaMora,
                    AcuerdosDePago,
                    new("[data-mora-acuerdo-incumplir]", "Incumplido",
                        "En el acuerdo activo, escribí el «Motivo», tocá «Marcar incumplido» y confirmá. No se puede reactivar: las cuotas vuelven a cobrarse por el circuito normal. El recorrido termina acá: lo confirmás vos.",
                        AccionPaso.Completar, Pantalla: FichaMora)
                ],
                PermisosTarea: [MoraGestionar],
                Requisito: new("un cliente en mora con un acuerdo de pago activo", "clientes-mora-acuerdo-activar")),
            // Registrar el pago pide gestionar la mora y cobrar cuotas a la vez (FichaCliente: puedeGestionar && puedeCobrar).
            new("clientes-mora-acuerdo-pago", "Registrar un pago del acuerdo", Introduccion, ClientesMora, [CobranzasMora, MoraVer],
                VistasFichaMora,
                [
                    AbrirFichaMora,
                    AcuerdosDePago,
                    new("[data-mora-acuerdo-pago]", "Registrar pago",
                        "En el acuerdo activo, elegí el «Medio de pago», anotá el «Comprobante» si hay y tocá «Registrar pago». El recorrido termina acá: registrás vos.",
                        AccionPaso.Completar, Pantalla: FichaMora)
                ],
                PermisosTarea: [MoraGestionar, CuotasPagar],
                Requisito: new("un cliente en mora con un acuerdo de pago activo", "clientes-mora-acuerdo-activar")),
            new("clientes-mora-acuerdo-cancelar", "Cancelar un acuerdo de pago", Introduccion, ClientesMora, [CobranzasMora, MoraVer],
                VistasFichaMora,
                [
                    AbrirFichaMora,
                    AcuerdosDePago,
                    new("[data-mora-acuerdo-cancelar]", "Cancelar",
                        "Escribí el «Motivo de la cancelación», tocá «Cancelar» y confirmá. No se puede reactivar. El recorrido termina acá: lo confirmás vos.",
                        AccionPaso.Completar, Pantalla: FichaMora)
                ],
                PermisosTarea: [MoraGestionar],
                Requisito: new("un cliente en mora con un acuerdo de pago en borrador o activo", "clientes-mora-acuerdo")),

            // ── Documentación ──
            new("clientes-documentos-buscar", "Buscar los documentos de un cliente", Introduccion, DocIndex, [DocsVer], VistasDocumentos,
                [
                    new("#filterForm", "Filtrar",
                        "En «Más filtros» elegís el cliente, el tipo de documento y el estado, por ejemplo los que faltan verificar."),
                    VerDocumentos,
                    new(Ancla("documento-ver"), "Ver y descargar",
                        "En cada documento, «Ver» abre su detalle y «Descargar» baja el archivo. El recorrido termina acá.")
                ],
                Requisito: new("al menos un documento de cliente subido", "clientes-documentos-subir")),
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
                ],
                PermisosTarea: [DocsSubir]),
            new("clientes-documentos-verificar", "Verificar un documento", Introduccion, DocIndex, [DocsVer], VistasDocumentos,
                [
                    new("#filterForm", "Buscá al cliente",
                        "Si son muchos, cuando termines el recorrido filtrá en «Más filtros» por cliente o por estado, por ejemplo los que faltan verificar."),
                    VerDocumentos,
                    new(Ancla("documento-verificar"), "Verificar",
                        "Si el documento está bien, tocá «Verificar» (la tilde) y confirmá. El recorrido termina acá: lo verificás vos.")
                ],
                PermisosTarea: [DocsVerificar],
                Requisito: new("un documento de cliente pendiente de verificar", "clientes-documentos-subir")),
            new("clientes-documentos-rechazar", "Rechazar un documento", Introduccion, DocIndex, [DocsVer], VistasDocumentos,
                [
                    new("#filterForm", "Buscá al cliente",
                        "Si son muchos, cuando termines el recorrido filtrá en «Más filtros» por cliente o por estado, por ejemplo los que faltan verificar."),
                    VerDocumentos,
                    new("[data-documento-rechazar]", "Rechazar",
                        "Si el documento está mal, tocá «Rechazar» (el círculo tachado) en su fila. Se abre una ventana.", AccionPaso.Tocar),
                    new("#modal-rechazar-motivo", "Motivo", "Escribí por qué lo rechazás. Es obligatorio.", AccionPaso.Completar),
                    new(Ancla("documento-rechazar-confirmar"), "Confirmar",
                        "Tocá «Rechazar». El recorrido termina acá: lo rechazás vos.")
                ],
                PermisosTarea: [DocsRechazar],
                Requisito: new("un documento de cliente pendiente o verificado", "clientes-documentos-subir")),
            // El botón pide subir y eliminar a la vez (_DocumentoFila: puedeSubirDocs && puedeEliminarDocs): el anterior se da de baja.
            new("clientes-documentos-reemplazar", "Reemplazar un documento", Introduccion, DocIndex, [DocsVer], VistasDocumentos,
                [
                    new("#filterForm", "Buscá al cliente",
                        "Si son muchos, cuando termines el recorrido filtrá en «Más filtros» por cliente o por estado, por ejemplo los que faltan verificar."),
                    VerDocumentos,
                    new("[data-documento-replace]", "Reemplazar",
                        "Tocá «Reemplazar» en el documento. Se abre la carga con ese documento elegido.", AccionPaso.Tocar),
                    new("#modal-dropZone", "Archivo",
                        "Elegí el archivo nuevo o arrastralo. PDF, JPG o PNG, de hasta 5 MB.", AccionPaso.Completar),
                    new("#btn-submit-upload-modal", "Subir",
                        "Tocá el botón de abajo para subirlo. El anterior queda reemplazado y el nuevo, pendiente de verificar. El recorrido termina acá: subís vos.")
                ],
                PermisosTarea: [DocsSubir, DocsEliminar],
                Requisito: new("al menos un documento de cliente subido", "clientes-documentos-subir")),
            new("clientes-documentos-eliminar", "Eliminar un documento", Introduccion, DocIndex, [DocsVer], VistasDocumentos,
                [
                    new("#filterForm", "Buscá al cliente",
                        "Si son muchos, cuando termines el recorrido filtrá en «Más filtros» por cliente o por estado, por ejemplo los que faltan verificar."),
                    VerDocumentos,
                    new(Ancla("documento-eliminar"), "Eliminar",
                        "Tocá «Eliminar» (el tacho) en el documento y confirmá. No se deshace. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [DocsEliminar],
                Requisito: new("al menos un documento de cliente subido", "clientes-documentos-subir")),
            // El contrato se prepara desde la venta: el recorrido empieza en el listado de ventas, como los de Ventas.
            new("clientes-datos-contrato", "Completar los datos del cliente para el contrato", Introduccion, VentaIndex, [VentasVer],
                ["Views/Venta/Index_tw.cshtml", "Views/Venta/_VentaFila.cshtml", "Views/Venta/Details_tw.cshtml",
                 "Views/ContratoVentaCredito/Preparar.cshtml"],
                [
                    new("#venta-buscar", "Buscá la venta",
                        "Escribí el número de venta o el cliente del crédito. La lista cambia mientras escribís; después seguí con «Siguiente».",
                        AccionPaso.Completar),
                    new("[data-ayuda-ancla=\"venta-ver\"]", "Abrí la venta", "Tocá «Ver» en la venta del crédito.", AccionPaso.Tocar),
                    // Quien puede editar la venta tiene «Completar venta» como botón principal, y «Generar contrato» queda en «Más acciones».
                    new("[data-ayuda-ancla=\"venta-mas-acciones\"]", "Más acciones", "Tocá «Más acciones».", AccionPaso.Tocar, Opcional: true,
                        Pantalla: VentaDetails),
                    new("[data-ayuda-ancla=\"venta-generar-contrato\"]", "Generar contrato",
                        "Tocá «Generar contrato». Aparece cuando el crédito ya tiene su plan de cuotas.", AccionPaso.Tocar, Pantalla: VentaDetails),
                    new("[data-ayuda-ancla=\"contrato-faltantes\"]", "Lo que falta",
                        "«Qué falta para poder generarlo» lista los datos que el contrato necesita y no están: del cliente, del garante, del crédito o de la plantilla.",
                        Pantalla: ContratoPreparar),
                    new("[data-ayuda-ancla=\"contrato-completar-cliente\"]", "Completar datos del cliente",
                        "Tocá «Completar datos del cliente»: la ficha se abre en otra pestaña. Cargá lo que falta, guardá y volvé acá a «Volver a verificar». El recorrido termina acá.",
                        Pantalla: ContratoPreparar)
                ],
                PermisosTarea: [ClientesEditar],
                Requisito: new("una venta con crédito personal con sus cuotas elegidas", "venta-credito"))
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
                Carpeta + "_BuscarYFicha.cshtml", "clientes-buscar-ficha", [],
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
                Carpeta + "_RevisarCredito.cshtml", "clientes-recalcular-aptitud", [],
                ["Views/Cliente/Details_tw.cshtml", "Views/Cliente/_LimitesPorPuntajeModal_tw.cshtml", "wwwroot/js/cliente-details.js",
                 "wwwroot/js/cliente-garante.js", "Controllers/ClienteController.cs"],
                OtrosRecorridos: ["clientes-actualizar-bcra", "clientes-puntaje-manual", "clientes-asignar-garante", "clientes-limites-puntaje"]),
            new("clientes-referencias", Clave, "Cargar las referencias de un cliente",
                "Anotar a quienes conocen al cliente y registrar si se las pudo verificar.",
                ["referencias", "referencia personal", "referencia laboral", "referencia comercial", "verificar referencia", "verificada"],
                [ClientesEditar], [ClienteDetails],
                Carpeta + "_Referencias.cshtml", "clientes-referencia-agregar", [],
                ["Views/Cliente/Details_tw.cshtml", "Views/ClienteReferencia/_ClienteReferenciasLista.cshtml", "wwwroot/js/cliente-referencias.js"],
                OtrosRecorridos: ["clientes-referencia-verificar", "clientes-referencia-baja"]),
            new("clientes-datos-contrato", Clave, "Completar los datos del cliente para el contrato",
                "Cargar los datos que le faltan al cliente para el contrato de un crédito personal.",
                ["contrato", "datos faltantes", "completar datos", "credito personal", "datos contractuales"],
                [ClientesEditar], [ConfigurarVenta, ContratoPreparar, ClienteEdit],
                Carpeta + "_DatosContrato.cshtml", "clientes-datos-contrato", [],
                ["Views/Shared/_CompletarDatosClienteModal.cshtml", "wwwroot/js/cliente-datos-contractuales.js",
                 "Views/Credito/ConfigurarVenta_tw.cshtml", "Views/ContratoVentaCredito/Preparar.cshtml"]),
            new("clientes-marcados", Clave, "Actuar sobre varios clientes marcados",
                "Exportar, desactivar, reactivar o dar de baja a varios clientes juntos.",
                ["marcar", "varios clientes", "seleccionar clientes", "desactivar", "reactivar", "exportar marcados", "baja masiva"],
                [ClientesExportar, ClientesEditar, ClientesEliminar], [ClienteIndex],
                Carpeta + "_ClientesMarcados.cshtml", "clientes-marcados-exportar", [],
                ["Views/Cliente/Index_tw.cshtml", "Views/Cliente/_ClientesResultados.cshtml", "wwwroot/js/cliente-index.js",
                 "Controllers/ClienteController.cs (CambiarActividadMarcados, EliminarMarcados)"],
                OtrosRecorridos: ["clientes-marcados-desactivar", "clientes-marcados-reactivar", "clientes-marcados-quitar", "clientes-marcados-baja"]),
            new("clientes-baja", Clave, "Dar de baja un cliente",
                "Sacar de la lista a un cliente que no se usa más. No se puede deshacer.",
                ["baja", "dar de baja", "eliminar cliente", "borrar cliente", "cliente duplicado"],
                [ClientesEliminar], [ClienteIndex, ClienteDetails, ClienteDelete],
                Carpeta + "_BajaCliente.cshtml", "clientes-baja", [],
                ["Views/Cliente/Delete_tw.cshtml", "Views/Cliente/Details_tw.cshtml", "Controllers/ClienteController.cs (Delete)",
                 "Services/ClienteService.cs (H-24)"]),
            new("clientes-creditos-consultar", Clave, "Consultar la cartera de créditos",
                "Ver los créditos de los clientes, cuánto deben y qué cuotas están vencidas.",
                ["creditos", "cartera", "cuotas", "cuotas vencidas", "en mora", "saldo pendiente", "plan de cuotas", "detalle del credito"],
                [CreditosVer], [CreditoIndex, CreditoDetails, CuotasVencidas],
                Carpeta + "_ConsultarCreditos.cshtml", "clientes-creditos-consultar", [],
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
                 "Services/CreditoService.cs"],
                OtrosRecorridos: ["clientes-adelantar-cuota", "clientes-pagar-varias-cuotas"]),
            new("clientes-punitorio", Clave, "Aplicar o anular un punitorio",
                "Ver el recargo por atraso de una cuota y aplicarlo o anularlo.",
                ["punitorio", "recargo por atraso", "interes por mora", "aplicar punitorio", "anular punitorio"],
                [PunitorioAplicar, PunitorioAnular], [CreditoDetails],
                Carpeta + "_Punitorio.cshtml", "clientes-punitorio-aplicar", [],
                ["Views/Credito/_PunitorioCuotaDetallePartial.cshtml", "wwwroot/js/credito-details.js",
                 "Controllers/CreditoController.cs (AplicarPunitorioCuota, AnularPunitorioCuota)"],
                OtrosRecorridos: ["clientes-punitorio-anular"]),
            new("clientes-aprobar-cancelar-credito", Clave, "Aprobar, rechazar o cancelar un crédito",
                "Decidir sobre un crédito que quedó pendiente o cancelar uno vigente. Cancelar no se deshace.",
                ["aprobar credito", "rechazar credito", "cancelar credito", "solicitado", "anular cuotas"],
                [CreditosAprobar], [CreditoDetails],
                Carpeta + "_AprobarCancelarCredito.cshtml", "clientes-credito-aprobar", [],
                ["Views/Credito/Details_tw.cshtml", "Controllers/CreditoController.cs (Aprobar, Rechazar, Cancelar)"],
                OtrosRecorridos: ["clientes-credito-rechazar", "clientes-credito-cancelar"]),
            new("clientes-mora-seguir", Clave, "Seguir la cobranza y la mora",
                "Ver qué clientes deben cuotas vencidas, las alertas y el proceso de mora.",
                ["mora", "cobranza", "morosos", "deudores", "alertas de mora", "clientes en mora", "proceso de mora", "registro de procesos"],
                [MoraVer], [MoraIndex, ClientesMora, MoraAlertas, MoraLogs],
                Carpeta + "_SeguirMora.cshtml", "clientes-mora-seguir", [],
                ["Views/Mora/Index.cshtml", "Views/Mora/ClientesMora.cshtml", "Views/Mora/Alertas.cshtml", "Views/Mora/Logs.cshtml",
                 "Helpers/NavegacionModulos.cs"],
                OtrosRecorridos: ["clientes-mora-ejecutar-proceso", "clientes-mora-alerta-leida", "clientes-mora-alerta-resolver"]),
            new("clientes-mora-gestionar", Clave, "Gestionar a un cliente en mora",
                "Anotar los llamados, las promesas de pago y los acuerdos con un cliente que debe cuotas.",
                ["gestion de mora", "llamado", "contacto", "promesa de pago", "acuerdo de pago", "refinanciar", "incumplido", "ficha de mora"],
                [MoraGestionar], [ClientesMora, FichaMora],
                Carpeta + "_GestionarMora.cshtml", "clientes-mora-promesa", [],
                ["Views/Mora/FichaCliente.cshtml",
                 "Controllers/MoraController.cs (RegistrarContacto, RegistrarPromesa, CrearAcuerdo, CambiarEstadoAcuerdo, RegistrarPagoAcuerdo)"],
                OtrosRecorridos: ["clientes-mora-contacto", "clientes-mora-acuerdo", "clientes-mora-acuerdo-activar", "clientes-mora-acuerdo-incumplido", "clientes-mora-acuerdo-pago", "clientes-mora-acuerdo-cancelar"]),
            new("clientes-documentos-buscar", Clave, "Buscar y revisar documentos de clientes",
                "Ver qué documentos tiene cada cliente, cuáles faltan verificar y cuáles vencieron.",
                ["documentacion", "documentos", "legajo", "dni", "recibo de sueldo", "pendientes", "vencidos", "descargar documento"],
                [DocsVer], [DocIndex, DocDetails, ClienteDetails],
                Carpeta + "_BuscarDocumentos.cshtml", "clientes-documentos-buscar", [],
                ["Views/DocumentoCliente/Index_tw.cshtml", "Views/DocumentoCliente/_DocumentoFila.cshtml", "Views/DocumentoCliente/Details_tw.cshtml"]),
            new("clientes-documentos-subir", Clave, "Subir, verificar o rechazar un documento",
                "Cargar un documento del cliente y dejar asentado si está bien.",
                ["subir documento", "cargar documento", "adjuntar", "verificar documento", "rechazar documento", "reemplazar", "eliminar documento",
                 "vencimiento"],
                [DocsSubir, DocsVerificar, DocsRechazar, DocsEliminar], [DocIndex, DocDetails, DocUpload, ClienteDetails],
                Carpeta + "_SubirDocumento.cshtml", "clientes-documentos-subir", [],
                ["Views/DocumentoCliente/Index_tw.cshtml", "wwwroot/js/documento-upload-modal.js", "Views/DocumentoCliente/_DocumentoFila.cshtml",
                 "Views/Cliente/Details_tw.cshtml", "Controllers/DocumentoClienteController.cs", "ViewModels/DocumentoClienteViewModel.cs"],
                OtrosRecorridos: ["clientes-documentos-verificar", "clientes-documentos-rechazar", "clientes-documentos-reemplazar", "clientes-documentos-eliminar"]),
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
