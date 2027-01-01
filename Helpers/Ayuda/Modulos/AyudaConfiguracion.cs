namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías y recorridos de Configuración (Ventas y cobros, Créditos y mora, Datos y documentos; el Dólar tiene su propio módulo, «moneda»,
    /// y Calidad de datos queda fuera de esta tanda). <see cref="CatalogoAyuda"/> los junta con los demás módulos. Cada función tiene su
    /// recorrido; ninguno guarda: los que terminan en un botón que guarda o confirma lo señalan sin tocarlo. Matriz:
    /// <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>.
    /// </summary>
    internal static class AyudaConfiguracion
    {
        public const string Clave = "configuracion";

        private static readonly PermisoAyuda ConfigVer = new("configuracion", "view");
        private static readonly PermisoAyuda ConfigEditar = new("configuracion", "update");
        private static readonly PermisoAyuda RecargoAtraso = new("configuracion", "managepunitorio");
        private static readonly PermisoAyuda Puntajes = new("configuracion", "recalcularscoringglobal");
        private static readonly PermisoAyuda MoraConfigurar = new("mora", "config");
        private static readonly PermisoAyuda MorasVer = new("cobranzas", "viewarrears");
        private static readonly PermisoAyuda DocPlantillas = new("documentos", "managetemplates");
        private static readonly PermisoAyuda DocReglas = new("documentos", "managerules");
        private static readonly PermisoAyuda DocTipos = new("documentos", "managetypes");
        private static readonly PermisoAyuda MonedaVer = new("moneda", "view");
        private static readonly PermisoAyuda CalidadVer = new("calidaddatos", "view");

        private static readonly PantallaAyuda MediosPago = new("ConfiguracionPago", "MediosPago");
        private static readonly PantallaAyuda CreditoPersonal = new("ConfiguracionPago", "CreditoPersonal");
        private static readonly PantallaAyuda Servicios = new("ServiciosVenta", "Index");
        private static readonly PantallaAyuda Rentabilidad = new("ConfiguracionRentabilidad", "Index");
        private static readonly PantallaAyuda Contrato = new("ConfiguracionContratoCredito", "Index");
        private static readonly PantallaAyuda PlantillasContrato = new("PlantillaContratoCredito", "Index");
        private static readonly PantallaAyuda PlantillaContratoNueva = new("PlantillaContratoCredito", "Create");
        private static readonly PantallaAyuda PlantillaContratoEditar = new("PlantillaContratoCredito", "Edit");
        private static readonly PantallaAyuda Vencimiento = new("VencimientoCreditos", "Index");
        private static readonly PantallaAyuda Mora = new("Mora", "ConfiguracionExpandida");
        private static readonly PantallaAyuda RecalculoPuntajes = new("Mantenimiento", "ScoringGlobal");
        private static readonly PantallaAyuda DatosCliente = new("ConfiguracionCliente", "Index");
        private static readonly PantallaAyuda Prefijos = new("PrefijosNumeracion", "Index");
        private static readonly PantallaAyuda DocPlantillasLista = new("DocumentosConfig", "Plantillas");
        private static readonly PantallaAyuda DocPlantillaEditar = new("DocumentosConfig", "PlantillaEdit");
        private static readonly PantallaAyuda DocReglasLista = new("DocumentosConfig", "Reglas");
        private static readonly PantallaAyuda DocReglaEditar = new("DocumentosConfig", "ReglaEdit");
        private static readonly PantallaAyuda DocPaquetes = new("DocumentosConfig", "Paquetes");
        private static readonly PantallaAyuda DocPaqueteEditar = new("DocumentosConfig", "PaqueteEdit");
        private static readonly PantallaAyuda DocTiposLista = new("DocumentosConfig", "Tipos");
        private static readonly PantallaAyuda DocTipoEditar = new("DocumentosConfig", "TipoEdit");
        private static readonly PantallaAyuda DocEmpresa = new("DocumentosConfig", "Empresa");
        private static readonly PantallaAyuda Inicio = new("Configuracion", "Index");
        private static readonly PantallaAyuda DocVariables = new("DocumentosConfig", "Variables");

        private const string VistaBarraGuardado = "Views/ConfiguracionCliente/_BarraGuardado.cshtml";
        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos escribís y elegís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"configuracion-{nombre}\"]";

        public static readonly ModuloAyuda Modulo = new(Clave, "Configuración", "settings",
            "Cómo se configuran los medios de pago, los envíos, el crédito personal, la mora, los prefijos y los documentos.");

        private static readonly PermisoAyuda RecargoAtrasoVer = new("configuracion", "viewpunitorio");
        private static readonly PermisoAyuda LimitesCredito = new("clientes", "managecreditlimits");

        private const string VistasPago = "Views/ConfiguracionPago/";
        private const string VistasDoc = "Views/DocumentosConfig/";
        private static readonly string[] VistasMedios =
            [VistasPago + "MediosPago_tw.cshtml", VistasPago + "_MediosPlanes.cshtml", VistasPago + "_MediosQuitados.cshtml", VistasPago + "_MediosDialogos.cshtml"];
        private static readonly string[] VistasCredito =
            [VistasPago + "CreditoPersonal_tw.cshtml", VistasPago + "_CreditoAtraso.cshtml", VistasPago + "_CreditoAtrasoCambiar.cshtml",
             VistasPago + "_CreditoDolares.cshtml", VistasPago + "_CreditosDolares.cshtml", VistaBarraGuardado];
        private static readonly string[] VistasPlantillasContrato =
            ["Views/PlantillaContratoCredito/Index.cshtml", "Views/PlantillaContratoCredito/CreateEdit.cshtml"];
        private static readonly string[] VistasDocPlantillas =
            [VistasDoc + "_Encabezado.cshtml", VistasDoc + "Plantillas.cshtml", VistasDoc + "PlantillaEdit.cshtml", VistasDoc + "_PlantillaDatos.cshtml",
             VistaBarraGuardado];
        private static readonly string[] VistasDocReglas = [VistasDoc + "_Encabezado.cshtml", VistasDoc + "Reglas.cshtml", VistasDoc + "ReglaEdit.cshtml", VistaBarraGuardado];
        private static readonly string[] VistasDocPaquetes =
            [VistasDoc + "_Encabezado.cshtml", VistasDoc + "Paquetes.cshtml", VistasDoc + "PaqueteEdit.cshtml", VistaBarraGuardado];
        private static readonly string[] VistasDocTipos = [VistasDoc + "_Encabezado.cshtml", VistasDoc + "Tipos.cshtml", VistasDoc + "TipoEdit.cshtml", VistaBarraGuardado];

        // Medios de pago: cada alta o cambio se hace en una ventana <dialog>; el motor no deja que Esc la cierre mientras corre el recorrido.
        private static readonly PasoRecorrido ElegirMedio = new(Ancla("medios-lista"), "El medio",
            "Tocá, en la lista de medios, el que querés cambiar, como «Tarjeta de crédito». En la computadora está a la izquierda; en el celular, arriba.", AccionPaso.Tocar, Navega: true);
        private static readonly PasoRecorrido ElegirMedioConTarjetas = new(Ancla("medios-lista"), "El medio",
            "Tocá, en la lista de medios, el que lleva tarjetas, como «Tarjeta de crédito». En la computadora está a la izquierda; en el celular, arriba.", AccionPaso.Tocar, Navega: true);
        private static readonly PasoRecorrido AbrirGrupo = new(Ancla("medios-grupo"), "La tarjeta",
            "Si la tarjeta está cerrada, tocala para ver sus cuotas.", AccionPaso.Completar);
        private static readonly PasoRecorrido EditarPlan = new(Ancla("medios-editar-plan"), "Editar",
            "Tocá «Editar» en las cuotas que querés cambiar.", AccionPaso.Tocar);
        private static readonly PasoRecorrido EditarTarjeta = new(Ancla("medios-editar-tarjeta"), "Editar tarjeta", "Tocá «Editar tarjeta».", AccionPaso.Tocar);
        private static readonly PasoRecorrido GuardarPlan = new(Ancla("medios-plan-pie"), "Guardar", "Tocá «Guardar». El recorrido termina acá: guardás vos.");
        private static readonly PasoRecorrido GuardarTarjeta = new(Ancla("medios-tarjeta-pie"), "Guardar", "Tocá «Guardar». El recorrido termina acá: guardás vos.");
        private static readonly PasoRecorrido GuardarMedio = new(Ancla("medios-medio-pie"), "Guardar", "Tocá «Guardar». El recorrido termina acá: guardás vos.");

        // Crédito personal: las secciones empiezan cerradas, salvo «Planes de cuotas». Lo de las ventanas se guarda con «Guardar cambios».
        private static readonly PasoRecorrido GuardarCredito = new("[data-cfg-barra]", "Guardar",
            "Tocá «Guardar cambios». El recorrido termina acá: guardás vos.");
        private static readonly PasoRecorrido AbrirPerfiles = new(Ancla("credito-perfiles"), "Perfiles", "Tocá «Perfiles de clientes».", AccionPaso.Tocar);
        private static readonly PasoRecorrido AbrirDolares = new(Ancla("credito-dolares"), "Dólares", "Tocá «Créditos en dólares».", AccionPaso.Tocar);
        private static PasoRecorrido Guardar(string boton) => new("[data-cfg-barra]", "Guardar", $"Tocá «{boton}». El recorrido termina acá: guardás vos.");

        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            // Inicio: se abre con el permiso de cualquier sección (ConfiguracionController no exige uno fijo). Es una consulta: muestra dónde
            // mirar y termina antes de abrir una sección.
            new("configuracion-inicio", "Ver qué falta configurar", Introduccion, Inicio, [],
                ["Views/Configuracion/Index.cshtml"],
                [
                    new(Ancla("inicio-faltan"), "Falta configurar",
                        "Lo que una venta va a rechazar mientras no se configure. «Configurar» te lleva al lugar donde se carga.", Opcional: true),
                    new(Ancla("inicio-secciones"), "Las secciones",
                        "Todas las secciones que podés abrir, agrupadas como en la barra de arriba. El recorrido termina acá: después, tocá la que quieras abrir.")
                ]),

            // Medios de pago

            new("configuracion-agregar-medio", "Agregar un medio de pago", Introduccion, MediosPago, [ConfigVer], VistasMedios,
                [
                    new(Ancla("medios-agregar-medio"), "Agregar medio", "Tocá «Agregar medio».", AccionPaso.Tocar),
                    new("#medios-medio-tipo", "Qué medio", "Elegí el «Medio de pago»: efectivo, transferencia, tarjeta y los demás.", AccionPaso.Completar),
                    new("#medios-medio-nombre", "Nombre", "Escribí el nombre con que lo ven los vendedores.", AccionPaso.Completar),
                    GuardarMedio
                ],
                PermisosTarea: [ConfigEditar]),
            new("configuracion-editar-medio", "Cambiar un medio de pago", Introduccion, MediosPago, [ConfigVer], VistasMedios,
                [
                    ElegirMedio,
                    new(Ancla("medios-editar-medio"), "Editar medio", "Tocá «Editar medio».", AccionPaso.Tocar),
                    new("#medios-medio-nombre", "Los datos", "Cambiá el nombre, la descripción o si se ofrece en las ventas.", AccionPaso.Completar),
                    GuardarMedio
                ],
                PermisosTarea: [ConfigEditar],
                Requisito: new("al menos un medio de pago", "configuracion-agregar-medio")),
            new("configuracion-eliminar-medio", "Eliminar un medio de pago", Introduccion, MediosPago, [ConfigVer], VistasMedios,
                [
                    ElegirMedio,
                    new(Ancla("medios-editar-medio"), "Editar medio", "Tocá «Editar medio».", AccionPaso.Tocar),
                    new("[data-medios-quitar]", "Eliminar",
                        "Tocá «Eliminar» y confirmá. Si después lo volvés a agregar, sus tarjetas y cuotas vuelven quitadas. El crédito personal no se puede eliminar mientras tenga planes activos: primero desactivalos en Crédito personal. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ConfigEditar],
                Requisito: new("al menos un medio de pago", "configuracion-agregar-medio")),
            new("configuracion-agregar-tarjeta", "Agregar una tarjeta", Introduccion, MediosPago, [ConfigVer], VistasMedios,
                [
                    ElegirMedioConTarjetas,
                    new(Ancla("medios-agregar-tarjeta"), "Agregar tarjeta", "Tocá «Agregar tarjeta».", AccionPaso.Tocar),
                    new("#medios-tarjeta-nombre", "Nombre", "Escribí el «Nombre de la tarjeta».", AccionPaso.Completar),
                    new("#medios-tarjeta-observaciones", "Observaciones", "Si hace falta, escribí algo que el vendedor tenga que saber.",
                        AccionPaso.Completar),
                    new(Ancla("medios-tarjeta-pie"), "Guardar",
                        "Tocá «Guardar». Después le agregás sus cuotas. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [ConfigEditar],
                Requisito: new("un medio de pago con tarjetas, como «Tarjeta de crédito»", "configuracion-agregar-medio")),
            new("configuracion-editar-tarjeta", "Cambiar una tarjeta", Introduccion, MediosPago, [ConfigVer], VistasMedios,
                [
                    ElegirMedioConTarjetas,
                    AbrirGrupo,
                    EditarTarjeta,
                    new("#medios-tarjeta-nombre", "Los datos", "Cambiá el nombre o las observaciones.", AccionPaso.Completar),
                    GuardarTarjeta
                ],
                PermisosTarea: [ConfigEditar],
                Requisito: new("una tarjeta cargada en un medio de pago", "configuracion-agregar-tarjeta")),
            new("configuracion-quitar-tarjeta", "Quitar una tarjeta", Introduccion, MediosPago, [ConfigVer], VistasMedios,
                [
                    ElegirMedioConTarjetas,
                    AbrirGrupo,
                    EditarTarjeta,
                    new("[data-medios-quitar]", "Quitar",
                        "Tocá «Quitar» y confirmá: la tarjeta deja de ofrecerse y pasa a «Quitado», desde donde la podés volver a usar. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ConfigEditar],
                Requisito: new("una tarjeta cargada en un medio de pago", "configuracion-agregar-tarjeta")),
            new("configuracion-agregar-cuotas", "Agregar cuotas", Introduccion, MediosPago, [ConfigVer], VistasMedios,
                [
                    ElegirMedio,
                    AbrirGrupo,
                    new(Ancla("medios-agregar-plan"), "Agregar cuotas",
                        "Tocá «Agregar cuotas». En un medio sin tarjetas, el botón puede decir «Agregar recargo o descuento».", AccionPaso.Tocar),
                    new("#medios-plan-cuotas", "Cuántas cuotas", "Escribí la «Cantidad de cuotas». 1 es un solo pago.", AccionPaso.Completar),
                    new(Ancla("medios-sentido"), "Qué se cobra", "En «¿Qué se cobra?», elegí recargo, descuento o sin recargo.", AccionPaso.Completar),
                    new("#medios-plan-porcentaje", "Porcentaje", "Escribí el «Porcentaje». Se aplica una sola vez sobre el total de la venta.",
                        AccionPaso.Completar, Opcional: true),
                    GuardarPlan
                ],
                PermisosTarea: [ConfigEditar],
                Requisito: new("al menos un medio de pago", "configuracion-agregar-medio")),
            new("configuracion-editar-cuotas", "Cambiar unas cuotas", Introduccion, MediosPago, [ConfigVer], VistasMedios,
                [
                    ElegirMedio,
                    AbrirGrupo,
                    EditarPlan,
                    new(Ancla("medios-sentido"), "Qué se cobra", "Cambiá lo que se cobra y el «Porcentaje».", AccionPaso.Completar),
                    GuardarPlan
                ],
                PermisosTarea: [ConfigEditar],
                Requisito: new("unas cuotas cargadas en un medio de pago", "configuracion-agregar-cuotas")),
            new("configuracion-editar-cuotas-juntas", "Cambiar todas las cuotas de una tarjeta juntas", Introduccion, MediosPago, [ConfigVer], VistasMedios,
                [
                    ElegirMedio,
                    AbrirGrupo,
                    new(Ancla("medios-editar-cuotas"), "Editar cuotas",
                        "Tocá «Editar cuotas»: se abre una ventana con todas las cuotas de esa tarjeta, una por fila.", AccionPaso.Tocar),
                    new(Ancla("medios-cuotas-filas"), "Cada cuota",
                        "En cada fila elegí en «¿Qué se cobra?» «Nada», «Recargo» o «Descuento», y escribí el «Porcentaje».", AccionPaso.Completar),
                    new(Ancla("medios-cuotas-pie"), "Guardar",
                        "Tocá «Guardar»: se guardan todas juntas, o ninguna si una tiene un error. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [ConfigEditar],
                Requisito: new("unas cuotas cargadas en un medio de pago", "configuracion-agregar-cuotas")),
            new("configuracion-quitar-cuotas", "Quitar unas cuotas", Introduccion, MediosPago, [ConfigVer], VistasMedios,
                [
                    ElegirMedio,
                    AbrirGrupo,
                    EditarPlan,
                    new("[data-medios-quitar]", "Quitar",
                        "Tocá «Quitar» y confirmá: esas cuotas dejan de ofrecerse y pasan a «Quitado». El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ConfigEditar],
                Requisito: new("unas cuotas cargadas en un medio de pago", "configuracion-agregar-cuotas")),
            new("configuracion-volver-a-usar", "Volver a usar una tarjeta o unas cuotas", Introduccion, MediosPago, [ConfigVer], VistasMedios,
                [
                    ElegirMedio,
                    new(Ancla("medios-quitados"), "Lo quitado", "Tocá «Quitado».", AccionPaso.Tocar),
                    new("[data-medios-clave]", "Volver a usar",
                        "Tocá «Volver a usar» en la tarjeta o en las cuotas: se ofrecen de nuevo en las ventas. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ConfigEditar],
                Requisito: new("una tarjeta o unas cuotas quitadas", "configuracion-quitar-cuotas")),

            // Envíos y armados, márgenes
            new("configuracion-envios", "Fijar los precios de envíos y armados", Introduccion, Servicios, [ConfigVer],
                ["Views/ServiciosVenta/Index_tw.cshtml", VistaBarraGuardado],
                [
                    new("[data-servicio]", "Cada servicio",
                        "En cada fila escribí el «Precio al cliente» y el «Costo», y elegí si se ofrece en las ventas.", AccionPaso.Completar),
                    Guardar("Guardar precios")
                ],
                PermisosTarea: [ConfigEditar]),
            new("configuracion-margenes", "Fijar los límites de margen", Introduccion, Rentabilidad, [ConfigVer],
                ["Views/ConfiguracionRentabilidad/Index_tw.cshtml", VistaBarraGuardado],
                [
                    new(Ancla("margenes-limites"), "Los límites",
                        "Escribí el «Margen bajo: menos de» y el «Margen alto: desde». El bajo tiene que ser menor que el alto.", AccionPaso.Completar),
                    new("[data-cfg-escala]", "Cómo queda", "La escala muestra qué margen cae en cada grupo."),
                    Guardar("Guardar")
                ],
                PermisosTarea: [ConfigEditar]),

            // Crédito personal
            new("configuracion-credito-plan", "Agregar un plan de crédito", Introduccion, CreditoPersonal, [ConfigVer], VistasCredito,
                [
                    new("[data-dialogo-abrir=\"m-cuota\"]", "Agregar un plan", "Tocá «Agregar un plan».", AccionPaso.Tocar),
                    new("#nuevaCuotaCantidad", "Cuántas cuotas", "Escribí la «Cantidad de cuotas».", AccionPaso.Completar),
                    new("#nuevaCuotaTasaMensual", "Recargo", "Escribí el «Recargo» por mes. Con 0, el plan no tiene recargo.", AccionPaso.Completar),
                    new("#nuevaCuotaActivo", "Desde cuándo", "Marcá «Ofrecerlo desde ahora» si ya se puede vender.", AccionPaso.Completar),
                    new(Ancla("credito-plan-pie"), "Agregar",
                        "Tocá «Agregar el plan»: se guarda junto con los demás cambios de la pantalla. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [ConfigEditar]),
            new("configuracion-credito-recargo", "Cambiar el recargo general y los gastos", Introduccion, CreditoPersonal, [ConfigVer],
                VistasCredito,
                [
                    new(Ancla("credito-recargo"), "Recargo general", "Tocá «Recargo general y gastos».", AccionPaso.Tocar),
                    new(Ancla("credito-recargo-campos"), "Los valores",
                        "Escribí el «Recargo general» por mes y los «Gastos administrativos».", AccionPaso.Completar),
                    GuardarCredito
                ],
                PermisosTarea: [ConfigEditar]),
            new("configuracion-credito-limites", "Cambiar el límite de crédito por puntaje", Introduccion, CreditoPersonal, [ConfigVer],
                VistasCredito,
                [
                    new(Ancla("credito-limites"), "Límites", "Tocá «Límite de crédito por puntaje».", AccionPaso.Tocar),
                    new(Ancla("credito-limites-campos"), "Cada puntaje",
                        "Escribí cuánto puede deber como máximo un cliente con cada puntaje.", AccionPaso.Completar),
                    GuardarCredito
                ],
                PermisosTarea: [ConfigEditar, LimitesCredito]),
            new("configuracion-credito-perfil-agregar", "Agregar un perfil de cliente", Introduccion, CreditoPersonal, [ConfigVer],
                VistasCredito,
                [
                    AbrirPerfiles,
                    new("[data-dialogo-abrir=\"m-perfil\"]", "Agregar un perfil", "Tocá «Agregar un perfil».", AccionPaso.Tocar),
                    new("#nuevoPerfilNombre", "Nombre", "Escribí el «Nombre» del perfil y, si querés, una descripción.", AccionPaso.Completar),
                    new("#nuevoPerfilMinCuotas", "Las condiciones",
                        "Escribí «Desde cuántas cuotas» y «Hasta cuántas cuotas» se le ofrece, los gastos y el recargo.", AccionPaso.Completar),
                    new(Ancla("credito-perfil-nuevo-pie"), "Agregar",
                        "Tocá «Agregar el perfil»: se guarda junto con los demás cambios de la pantalla. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [ConfigEditar]),
            new("configuracion-credito-perfil-cambiar", "Cambiar un perfil de cliente", Introduccion, CreditoPersonal, [ConfigVer],
                VistasCredito,
                [
                    AbrirPerfiles,
                    new(Ancla("credito-perfil-cambiar"), "Cambiar", "Tocá «Cambiar» en el perfil.", AccionPaso.Tocar),
                    new(Ancla("credito-perfil-datos"), "Los datos", "Cambiá lo que haga falta: nombre, cuotas, gastos y recargo.", AccionPaso.Completar),
                    new(Ancla("credito-perfil-pie"), "Guardar",
                        "Tocá «Guardar el perfil»: se guarda junto con los demás cambios de la pantalla. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [ConfigEditar],
                Requisito: new("al menos un perfil de cliente", "configuracion-credito-perfil-agregar")),
            new("configuracion-credito-referencias", "Pedir referencias del cliente", Introduccion, CreditoPersonal, [ConfigVer], VistasCredito,
                [
                    new(Ancla("credito-referencias"), "Referencias", "Tocá «Referencias del cliente».", AccionPaso.Tocar),
                    new(Ancla("credito-referencias-campos"), "Cuántas",
                        "En «Pedir al menos», escribí cuántas referencias verificadas tiene que tener el cliente.", AccionPaso.Completar),
                    GuardarCredito
                ],
                PermisosTarea: [ConfigEditar]),
            new("configuracion-credito-colores", "Cambiar los colores de la cuota al simular", Introduccion, CreditoPersonal, [ConfigVer],
                VistasCredito,
                [
                    new(Ancla("credito-colores"), "Colores", "Tocá «Colores de la cuota al simular».", AccionPaso.Tocar),
                    new(Ancla("credito-colores-campos"), "Los límites",
                        "Escribí hasta qué porcentaje la cuota se ve verde y hasta cuál amarilla. Es solo una guía visual: no decide si el cliente puede comprar.",
                        AccionPaso.Completar),
                    GuardarCredito
                ],
                PermisosTarea: [ConfigEditar]),
            new("configuracion-credito-atraso", "Cambiar el recargo por atraso", Introduccion, CreditoPersonal, [ConfigVer], VistasCredito,
                [
                    new(Ancla("credito-atraso"), "Recargo por atraso", "Tocá «Recargo por atraso».", AccionPaso.Tocar),
                    new("[data-dialogo-abrir=\"m-punitorio\"]", "Cambiar", "Tocá «Cambiar».", AccionPaso.Tocar),
                    new("#pun-valores", "Los valores",
                        "Escribí el «Recargo», «Cada» cuántos días se suma y cuántos días de atraso no se cobran.", AccionPaso.Completar),
                    new("#pun-motivo", "Motivo", "Escribí el «Motivo» del cambio.", AccionPaso.Completar),
                    new(Ancla("credito-atraso-pie"), "Guardar",
                        "Tocá «Guardar el recargo»: rige desde la fecha que elegiste y los anteriores no se borran. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [RecargoAtrasoVer, RecargoAtraso]),
            new("configuracion-credito-dolares", "Permitir créditos en dólares", Introduccion, CreditoPersonal, [ConfigVer], VistasCredito,
                [
                    AbrirDolares,
                    new("[data-dialogo-abrir=\"m-usd-global\"]", "Permitir",
                        "Tocá «Permitir». Si ya se permiten, el botón dice «Dejar de otorgar».", AccionPaso.Tocar),
                    new(Ancla("credito-usd-global-pie"), "Confirmar",
                        "Escribí el «Motivo» y tocá el botón para confirmar. El recorrido termina acá: lo confirmás vos.", AccionPaso.Completar)
                ],
                PermisosTarea: [ConfigEditar]),
            new("configuracion-credito-dolares-plan", "Admitir dólares en un plan", Introduccion, CreditoPersonal, [ConfigVer], VistasCredito,
                [
                    AbrirDolares,
                    new(Ancla("credito-usd-plan"), "Admitir dólares",
                        "Tocá «Admitir dólares» en el plan. Si ya los admite, el botón dice «Dejar solo en pesos».", AccionPaso.Tocar),
                    new(Ancla("credito-usd-plan-pie"), "Confirmar",
                        "Escribí el «Motivo» y tocá el botón para confirmar. El recorrido termina acá: lo confirmás vos.", AccionPaso.Completar)
                ],
                PermisosTarea: [ConfigEditar],
                Requisito: new("al menos un plan de crédito", "configuracion-credito-plan")),
            new("configuracion-credito-dolares-condiciones", "Cambiar el recargo y los gastos en dólares", Introduccion, CreditoPersonal,
                [ConfigVer], VistasCredito,
                [
                    AbrirDolares,
                    new(Ancla("credito-usd-condiciones"), "Recargo y gastos", "Tocá «Cambiar recargo y gastos» en el plan.", AccionPaso.Tocar),
                    new(Ancla("credito-usd-condiciones-pie"), "Guardar",
                        "Escribí el «Recargo en dólares», los «Gastos, en pesos» y el «Motivo», y tocá «Guardar». El recorrido termina acá: guardás vos.",
                        AccionPaso.Completar)
                ],
                PermisosTarea: [ConfigEditar],
                Requisito: new("al menos un plan de crédito", "configuracion-credito-plan")),

            // Contrato de crédito
            new("configuracion-contrato-plantilla", "Cambiar la plantilla del contrato", Introduccion, Contrato, [ConfigVer],
                ["Views/ConfiguracionContratoCredito/Index_tw.cshtml"],
                [
                    new(Ancla("contrato-condiciones"), "Nombre y vigencia", "Revisá «Nombre y vigencia»: el nombre, si está activa y desde cuándo rige.", AccionPaso.Completar),
                    new(Ancla("contrato-vendedor"), "Quién vende", "Los «Datos del vendedor» salen de «Datos de la empresa» y acá no se cambian."),
                    new(Ancla("contrato-textos"), "Textos", "Escribí los «Textos legales» del contrato y del pagaré.", AccionPaso.Completar),
                    new(Ancla("contrato-acciones"), "Guardar", "Tocá «Guardar plantilla». El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [ConfigEditar]),
            new("configuracion-contrato-credito", "Crear una plantilla de contrato", Introduccion, PlantillasContrato, [ConfigVer],
                VistasPlantillasContrato,
                [
                    new(Ancla("contrato-nueva"), "Nueva plantilla", "Tocá «Nueva plantilla».", AccionPaso.Tocar),
                    new("#pl-panel-general", "Nombre y vigencia",
                        "Escribí el «Nombre de la plantilla» y desde cuándo se usa. «Vigente hasta» es opcional.",
                        AccionPaso.Completar, Pantalla: PlantillaContratoNueva),
                    new("#pl-panel-vendedor", "Datos del vendedor",
                        "Ya están los datos de quien vende: salen de «Datos de la empresa» y acá no se cambian.",
                        Pantalla: PlantillaContratoNueva),
                    new("#pl-panel-contrato", "Texto del contrato",
                        "Escribí el texto del contrato. Los botones de arriba agregan los datos que se completan solos. El del pagaré va más abajo, en «Texto del pagaré».",
                        AccionPaso.Completar, Pantalla: PlantillaContratoNueva),
                    new(Ancla("contrato-guardar"), "Crear",
                        "Cuando estén los textos, tocá «Crear plantilla». El recorrido termina acá: guardás vos.",
                        Pantalla: PlantillaContratoNueva)
                ],
                PermisosTarea: [ConfigEditar]),
            new("configuracion-contrato-editar", "Cambiar una plantilla de contrato", Introduccion, PlantillasContrato, [ConfigVer],
                VistasPlantillasContrato,
                [
                    new(Ancla("contrato-editar"), "Editar", "Tocá «Editar» en la plantilla.", AccionPaso.Tocar),
                    new("#pl-panel-general", "Nombre y vigencia", "Revisá el nombre y desde cuándo se usa.",
                        AccionPaso.Completar, Pantalla: PlantillaContratoEditar),
                    new("#pl-panel-contrato", "Texto del contrato", "Cambiá el texto del contrato. El del pagaré va más abajo, en «Texto del pagaré».",
                        AccionPaso.Completar, Pantalla: PlantillaContratoEditar),
                    new(Ancla("contrato-guardar"), "Guardar", "Tocá «Guardar cambios». El recorrido termina acá: guardás vos.",
                        Pantalla: PlantillaContratoEditar)
                ],
                PermisosTarea: [ConfigEditar]),
            new("configuracion-contrato-activar", "Desactivar o activar una plantilla de contrato", Introduccion, PlantillasContrato, [ConfigVer],
                VistasPlantillasContrato,
                [
                    new(Ancla("contrato-tarjeta"), "La plantilla", "Buscá la plantilla que querés desactivar o activar.", AccionPaso.Completar),
                    new(Ancla("contrato-activa"), "Desactivar o activar",
                        "Tocá «Desactivar» o «Activar» en la plantilla y confirmá. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ConfigEditar]),
            new("configuracion-contrato-aplicar", "Aplicar la plantilla al contrato impreso", Introduccion, PlantillasContrato, [ConfigVer],
                VistasPlantillasContrato,
                [
                    new(Ancla("contrato-tarjeta"), "La plantilla en uso",
                        "Revisá que la plantilla en uso tenga el texto que querés imprimir.", AccionPaso.Completar),
                    new(Ancla("contrato-aplicar"), "Aplicar",
                        "Si el contrato impreso todavía no usa esa plantilla, tocá «Aplicar al impreso» y confirmá. Los contratos ya emitidos no cambian. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ConfigEditar],
                Requisito: new("una plantilla de contrato en uso con cambios que el contrato impreso todavía no tiene", "configuracion-contrato-editar")),

            // Créditos sin confirmar, mora y puntajes
            // VencimientoCreditos.Index recibe un CancellationToken, que la prueba de pantallas sin id toma como obligatorio: se llega desde
            // Crédito personal, por las secciones del grupo «Créditos y mora».
            new("configuracion-credito-sin-confirmar", "Cancelar solas las ventas a crédito sin confirmar", Introduccion, CreditoPersonal,
                [ConfigVer], ["Views/Shared/_ModuloSubTabsNav.cshtml", "Views/VencimientoCreditos/Index_tw.cshtml", VistaBarraGuardado],
                [
                    new("[data-ayuda-ancla=\"modulo-vistas\"]", "La sección", "Tocá «Ventas a crédito sin confirmar», arriba.", AccionPaso.Tocar,
                        Navega: true),
                    new("[data-vencimiento-interruptor]", "Encendido o apagado",
                        "Este aviso dice si en esta instalación las ventas se cancelan solas o no.", Pantalla: Vencimiento),
                    new("#vto-dias-unidad", "A los cuántos días",
                        "En «Cancelar a los», escribí cuántos días sin movimiento puede quedar una venta. Vacío o 0: no se cancela ninguna.",
                        AccionPaso.Completar, Pantalla: Vencimiento),
                    new("[data-vencimiento-simulacion]", "Qué pasaría hoy", "Acá ves qué ventas se cancelarían hoy con esos días.",
                        Pantalla: Vencimiento),
                    new("[data-cfg-barra]", "Guardar", "Tocá «Guardar». El recorrido termina acá: guardás vos.", Pantalla: Vencimiento)
                ],
                PermisosTarea: [ConfigEditar]),
            new("configuracion-mora", "Configurar la mora", Introduccion, Mora, [MorasVer, MoraConfigurar],
                ["Views/Mora/ConfiguracionExpandida.cshtml", VistaBarraGuardado],
                [
                    new(Ancla("mora-aviso"), "Aviso antes del vencimiento",
                        "Escribí cuántos días antes se avisa que una cuota está por vencer. Si lo dejás vacío, son 5 días.",
                        AccionPaso.Completar),
                    new(Ancla("mora-gracia"), "Cuándo entra en mora",
                        "Escribí cuántos días después de vencida una cuota se cuenta en mora. Con 0, entra al día siguiente. No cambia el recargo por atraso.",
                        AccionPaso.Completar),
                    new(Ancla("mora-acuerdo"), "Acuerdos de pago",
                        "Escribí cuántos días sin pagar dan por incumplido un acuerdo. Los acuerdos activos conservan sus días.",
                        AccionPaso.Completar),
                    new(Ancla("mora-revision"), "Revisión de cuotas",
                        "Elegí si el sistema revisa las cuotas solo todos los días, a qué hora, y si además marca las vencidas y recalcula los puntajes.",
                        AccionPaso.Completar),
                    new("[data-cfg-barra]", "Guardar",
                        "Cuando esté todo, tocá «Guardar cambios». El recorrido termina acá: guardás vos.")
                ]),
            // Los dos botones envían: es el recorrido de la pantalla, sin pasos de tarea.
            new("configuracion-recalcular-puntajes", "Recalcular los puntajes", Introduccion, RecalculoPuntajes, [Puntajes],
                ["Views/Mantenimiento/ScoringGlobal_tw.cshtml"],
                [
                    new(Ancla("puntajes-ver"), "Mirar sin guardar",
                        "«Ver qué cambiaría» vuelve a calcular el puntaje de los clientes activos y te dice a cuántos les cambiaría. No guarda nada."),
                    new(Ancla("puntajes-aplicar"), "Guardar los nuevos",
                        "«Aplicar» guarda los puntajes nuevos y cada cambio queda en el historial del cliente. Si algo falla, no se guarda ninguno. Los puestos a mano no cambian. El recorrido termina acá: lo confirmás vos.")
                ]),

            // Datos del cliente y prefijos
            new("configuracion-datos-cliente", "Avisar cuándo revisar los datos de un cliente", Introduccion, DatosCliente, [ConfigVer],
                ["Views/ConfiguracionCliente/Index_tw.cshtml", VistaBarraGuardado],
                [
                    new(Ancla("cliente-aviso"), "El aviso", "Dejalo encendido para que el sistema pida revisar la ficha de cada cliente.",
                        AccionPaso.Completar),
                    new(Ancla("cliente-plazo"), "Cada cuánto", "En «Avisar cada», escribí cada cuántos días.", AccionPaso.Completar),
                    new("[data-cfg-resumen]", "Cómo queda", "Acá ves cómo queda el aviso."),
                    Guardar("Guardar")
                ],
                PermisosTarea: [ConfigEditar]),
            new("configuracion-prefijos", "Cambiar los prefijos de numeración", Introduccion, Prefijos, [ConfigVer],
                ["Views/PrefijosNumeracion/Index_tw.cshtml", VistaBarraGuardado],
                [
                    new("[data-cfg-prefijo]", "Las letras",
                        "Escribí con qué letras empieza el número de cada documento. Si te equivocás, «Volver al original» lo deja como venía.",
                        AccionPaso.Completar),
                    Guardar("Guardar prefijos")
                ],
                PermisosTarea: [ConfigEditar]),

            // Documentos
            new("configuracion-doc-plantilla-nueva", "Crear una plantilla de documento", Introduccion, DocPlantillasLista, [DocPlantillas],
                VistasDocPlantillas,
                [
                    new(Ancla("doc-nuevo"), "Nueva plantilla", "Tocá «Nueva plantilla».", AccionPaso.Tocar),
                    new(Ancla("doc-plantilla-datos"), "Los datos", "Escribí el nombre, elegí el «Tipo de documento» y si queda activa.",
                        AccionPaso.Completar, Pantalla: DocPlantillaEditar),
                    new("#doc-contenido", "El texto",
                        "Escribí el «Texto del documento». Con «Insertar dato» sumás los datos que se completan solos.",
                        AccionPaso.Completar, Pantalla: DocPlantillaEditar),
                    new("[data-doc-previa]", "Así queda", "Acá ves cómo sale el documento con datos de ejemplo.", Pantalla: DocPlantillaEditar),
                    new("[data-cfg-barra]", "Guardar", "Tocá «Guardar plantilla». El recorrido termina acá: guardás vos.", Pantalla: DocPlantillaEditar)
                ]),
            new("configuracion-doc-plantilla-editar", "Cambiar el texto de un documento", Introduccion, DocPlantillasLista, [DocPlantillas],
                VistasDocPlantillas,
                [
                    new(Ancla("doc-plantilla-editar"), "Editar", "Tocá «Editar» en la plantilla.", AccionPaso.Tocar),
                    new("#doc-contenido", "El texto",
                        "Cambiá el «Texto del documento». Con «Insertar dato» sumás los datos que se completan solos.",
                        AccionPaso.Completar, Pantalla: DocPlantillaEditar),
                    new("[data-doc-previa]", "Así queda", "Acá ves cómo sale con datos de ejemplo.", Pantalla: DocPlantillaEditar),
                    new("[data-cfg-barra]", "Guardar",
                        "Tocá «Guardar plantilla». Si querés, contá en «Qué cambiaste (opcional)» qué tocaste. El recorrido termina acá: guardás vos.",
                        Pantalla: DocPlantillaEditar)
                ],
                Requisito: new("al menos una plantilla de documento", "configuracion-doc-plantilla-nueva")),
            new("configuracion-doc-plantilla-version", "Volver a un texto anterior", Introduccion, DocPlantillasLista, [DocPlantillas],
                VistasDocPlantillas,
                [
                    new(Ancla("doc-plantilla-editar"), "Editar", "Tocá «Editar» en la plantilla.", AccionPaso.Tocar),
                    new(Ancla("doc-versiones"), "Versiones", "Tocá «Versiones anteriores».", AccionPaso.Tocar, Pantalla: DocPlantillaEditar),
                    new(Ancla("doc-version-volver"), "Volver",
                        "Tocá «Volver a este texto» en la versión que querés y confirmá. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: DocPlantillaEditar)
                ],
                Requisito: new("una plantilla de documento con el texto cambiado al menos una vez", "configuracion-doc-plantilla-editar")),
            new("configuracion-doc-plantilla-activar", "Desactivar o activar una plantilla de documento", Introduccion, DocPlantillasLista,
                [DocPlantillas], VistasDocPlantillas,
                [
                    new(Ancla("doc-plantilla-mas"), "Más", "Tocá «Más» en la plantilla.", AccionPaso.Tocar),
                    new(Ancla("doc-plantilla-activa"), "Desactivar o activar",
                        "Tocá «Desactivar» o «Activar» y confirmá. El recorrido termina acá: lo confirmás vos.")
                ],
                Requisito: new("al menos una plantilla de documento", "configuracion-doc-plantilla-nueva")),
            new("configuracion-doc-regla-nueva", "Crear una regla de documento", Introduccion, DocReglasLista, [DocReglas], VistasDocReglas,
                [
                    new(Ancla("doc-nuevo"), "Nueva regla", "Tocá «Nueva regla».", AccionPaso.Tocar),
                    new(Ancla("doc-regla-que"), "Cuándo y qué",
                        "Elegí «Cuando» se genera y qué documento o paquete «Se genera».", AccionPaso.Completar, Pantalla: DocReglaEditar),
                    new(Ancla("doc-regla-condiciones"), "Solo si",
                        "Si hace falta, sumá en «Solo si» las condiciones que tiene que cumplir la operación.", AccionPaso.Completar,
                        Pantalla: DocReglaEditar),
                    new(Ancla("doc-regla-nombre"), "Nombre", "Escribí el «Nombre de la regla».", AccionPaso.Completar, Pantalla: DocReglaEditar),
                    new("[data-cfg-barra]", "Guardar", "Tocá «Guardar regla». El recorrido termina acá: guardás vos.", Pantalla: DocReglaEditar)
                ]),
            new("configuracion-doc-regla-editar", "Cambiar una regla de documento", Introduccion, DocReglasLista, [DocReglas], VistasDocReglas,
                [
                    new(Ancla("doc-regla-editar"), "Editar", "Tocá «Editar» en la regla.", AccionPaso.Tocar),
                    new(Ancla("doc-regla-que"), "Cuándo y qué", "Cambiá «Cuando» se genera o qué «Se genera».", AccionPaso.Completar,
                        Pantalla: DocReglaEditar),
                    new(Ancla("doc-regla-condiciones"), "Solo si", "Cambiá las condiciones de «Solo si», si hace falta.", AccionPaso.Completar,
                        Pantalla: DocReglaEditar),
                    new("[data-cfg-barra]", "Guardar", "Tocá «Guardar regla». El recorrido termina acá: guardás vos.", Pantalla: DocReglaEditar)
                ],
                Requisito: new("al menos una regla de documento", "configuracion-doc-regla-nueva")),
            new("configuracion-doc-regla-activar", "Desactivar o activar una regla de documento", Introduccion, DocReglasLista, [DocReglas],
                VistasDocReglas,
                [
                    new(Ancla("doc-regla-mas"), "Más", "Tocá «Más» en la regla.", AccionPaso.Tocar),
                    new(Ancla("doc-regla-activa"), "Desactivar o activar",
                        "Tocá «Desactivar» o «Activar» y confirmá. El recorrido termina acá: lo confirmás vos.")
                ],
                Requisito: new("al menos una regla de documento", "configuracion-doc-regla-nueva")),
            new("configuracion-doc-regla-eliminar", "Eliminar una regla de documento", Introduccion, DocReglasLista, [DocReglas], VistasDocReglas,
                [
                    new(Ancla("doc-regla-mas"), "Más", "Tocá «Más» en la regla.", AccionPaso.Tocar),
                    new(Ancla("doc-regla-eliminar"), "Eliminar",
                        "Tocá «Eliminar» y confirmá. No se puede deshacer: si solo querés que deje de usarse, desactivala. El recorrido termina acá: lo confirmás vos.")
                ],
                Requisito: new("al menos una regla de documento", "configuracion-doc-regla-nueva")),
            new("configuracion-doc-paquete-nuevo", "Crear un paquete de documentos", Introduccion, DocPaquetes, [DocReglas], VistasDocPaquetes,
                [
                    new(Ancla("doc-nuevo"), "Nuevo paquete", "Tocá «Nuevo paquete».", AccionPaso.Tocar),
                    new(Ancla("doc-paquete-nombre"), "Nombre", "Escribí el «Nombre» del paquete.", AccionPaso.Completar, Pantalla: DocPaqueteEditar),
                    new(Ancla("doc-paquete-documentos"), "Los documentos",
                        "Con «Agregar documento» sumá cada uno, en el orden en que se imprimen.", AccionPaso.Completar, Pantalla: DocPaqueteEditar),
                    new("[data-cfg-barra]", "Guardar", "Tocá «Guardar paquete». El recorrido termina acá: guardás vos.", Pantalla: DocPaqueteEditar)
                ]),
            new("configuracion-doc-paquete-editar", "Cambiar un paquete de documentos", Introduccion, DocPaquetes, [DocReglas], VistasDocPaquetes,
                [
                    new(Ancla("doc-paquete-editar"), "Editar", "Tocá «Editar» en el paquete.", AccionPaso.Tocar),
                    new(Ancla("doc-paquete-documentos"), "Los documentos",
                        "Sumá, sacá o cambiá de orden los documentos del paquete.", AccionPaso.Completar, Pantalla: DocPaqueteEditar),
                    new("[data-cfg-barra]", "Guardar", "Tocá «Guardar paquete». El recorrido termina acá: guardás vos.", Pantalla: DocPaqueteEditar)
                ],
                Requisito: new("al menos un paquete de documentos", "configuracion-doc-paquete-nuevo")),
            new("configuracion-doc-tipo-nuevo", "Crear un tipo de documento", Introduccion, DocTiposLista, [DocTipos], VistasDocTipos,
                [
                    new(Ancla("doc-nuevo"), "Nuevo tipo", "Tocá «Nuevo tipo».", AccionPaso.Tocar),
                    new(Ancla("doc-tipo-datos"), "Los datos",
                        "Escribí el «Nombre», con qué letras «Sus números empiezan con» y elegí la «Categoría».", AccionPaso.Completar,
                        Pantalla: DocTipoEditar),
                    new("[data-cfg-barra]", "Guardar", "Tocá «Guardar tipo». El recorrido termina acá: guardás vos.", Pantalla: DocTipoEditar)
                ]),
            new("configuracion-doc-tipo-editar", "Cambiar un tipo de documento", Introduccion, DocTiposLista, [DocTipos], VistasDocTipos,
                [
                    new(Ancla("doc-tipo-editar"), "Editar", "Tocá «Editar» en el tipo.", AccionPaso.Tocar),
                    new(Ancla("doc-tipo-datos"), "Los datos", "Cambiá el nombre, las letras o la categoría.", AccionPaso.Completar,
                        Pantalla: DocTipoEditar),
                    new("[data-cfg-barra]", "Guardar", "Tocá «Guardar tipo». El recorrido termina acá: guardás vos.", Pantalla: DocTipoEditar)
                ],
                Requisito: new("al menos un tipo de documento", "configuracion-doc-tipo-nuevo")),
            new("configuracion-doc-empresa", "Cargar los datos de la empresa", Introduccion, DocEmpresa, [DocPlantillas],
                [VistasDoc + "Empresa.cshtml", VistaBarraGuardado],
                [
                    new(Ancla("doc-empresa-datos"), "Quién vende",
                        "En «Quién vende», completá el «Nombre o razón social», el CUIT y los demás datos.", AccionPaso.Completar),
                    new(Ancla("doc-empresa-pagare"), "Pagarés y contratos", "Completá los datos de «Pagarés y contratos».", AccionPaso.Completar),
                    Guardar("Guardar datos")
                ]),
            new("configuracion-doc-variables", "Buscar un dato para los documentos", Introduccion, DocVariables, [DocPlantillas],
                [VistasDoc + "Variables.cshtml"],
                [
                    new("#doc-vars-filtro", "Buscar", "En «Buscar un dato», escribí lo que buscás: saldo, cuota, documento.", AccionPaso.Completar),
                    new("[data-doc-ref-grupo]", "Los datos", "Cada grupo muestra sus datos y cómo escribirlos en el texto del documento.")
                ])
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("configuracion-inicio", Clave, "Ver qué falta configurar",
                "Lo que una venta va a rechazar mientras no se configure, y todas las secciones de Configuración que podés abrir.",
                ["inicio", "configuracion", "falta configurar", "que falta", "secciones", "pendientes", "ajustes"],
                [ConfigVer, MonedaVer, MoraConfigurar, Puntajes, DocPlantillas, DocReglas, DocTipos, CalidadVer], [Inicio],
                "~/Views/Ayuda/Guias/Configuracion/_Inicio.cshtml", "configuracion-inicio", [],
                ["Views/Configuracion/Index.cshtml", "Controllers/ConfiguracionController.cs", "Helpers/ConfiguracionInicioUi.cs",
                 "Helpers/NavegacionConfiguracion.cs"],
                // Con secciones de un solo grupo la entrada lleva directo a ellas: Inicio no se ve y su recorrido no tendría dónde seguir.
                Condicion: NavegacionConfiguracion.LlevaAInicio),
            new("configuracion-medios-pago", Clave, "Cargar los medios de pago, las tarjetas y las cuotas",
                "Elegir qué medios se ofrecen en las ventas y, en las tarjetas, en cuántas cuotas y con qué recargo o descuento.",
                ["medios de pago", "tarjeta", "tarjeta de credito", "tarjeta de debito", "cuotas", "recargo", "descuento", "efectivo",
                 "transferencia", "mercado pago", "quitar tarjeta", "volver a usar", "eliminar medio"],
                [ConfigEditar], [MediosPago],
                "~/Views/Ayuda/Guias/Configuracion/_MediosPago.cshtml", "configuracion-agregar-cuotas", [],
                ["Views/ConfiguracionPago/MediosPago_tw.cshtml", "Views/ConfiguracionPago/_MediosDialogos.cshtml",
                 "Views/ConfiguracionPago/_MediosPlanes.cshtml", "Views/ConfiguracionPago/_MediosQuitados.cshtml", "Helpers/MediosPagoUi.cs",
                 "wwwroot/js/configuracion-pagos.js", "Controllers/ConfiguracionPagoController.cs"],
                OtrosRecorridos: ["configuracion-agregar-tarjeta", "configuracion-editar-cuotas", "configuracion-editar-cuotas-juntas", "configuracion-quitar-cuotas",
                    "configuracion-editar-tarjeta", "configuracion-quitar-tarjeta", "configuracion-volver-a-usar", "configuracion-agregar-medio",
                    "configuracion-editar-medio", "configuracion-eliminar-medio"]),
            new("configuracion-envios-armados", Clave, "Fijar los precios de envíos y armados",
                "Cuánto se le cobra al cliente por cada envío y armado, cuánto te cuesta y cuáles se ofrecen.",
                ["envio", "envios", "armado", "armados", "flete", "costo de envio", "precio de envio", "servicios"],
                [ConfigEditar], [Servicios],
                "~/Views/Ayuda/Guias/Configuracion/_EnviosArmados.cshtml", "configuracion-envios", [],
                ["Views/ServiciosVenta/Index_tw.cshtml", "Controllers/ServiciosVentaController.cs", VistaBarraGuardado]),
            new("configuracion-rentabilidad", Clave, "Fijar los límites de margen",
                "Desde qué porcentaje un producto deja poca o mucha ganancia en el reporte de márgenes.",
                ["rentabilidad", "margen", "margenes", "ganancia", "margen bajo", "margen alto", "reporte de margenes"],
                [ConfigEditar], [Rentabilidad],
                "~/Views/Ayuda/Guias/Configuracion/_Rentabilidad.cshtml", "configuracion-margenes", [],
                ["Views/ConfiguracionRentabilidad/Index_tw.cshtml", "Controllers/ConfiguracionRentabilidadController.cs"]),
            new("configuracion-credito-personal", Clave, "Configurar el crédito personal",
                "Planes de cuotas, recargo general y gastos, límites por puntaje, perfiles, referencias y el recargo por atraso.",
                ["credito personal", "planes", "plan de cuotas", "recargo", "gastos administrativos", "limite de credito", "puntaje",
                 "perfiles", "referencias", "recargo por atraso", "punitorio", "creditos en dolares", "cuotas sin recargo"],
                [ConfigEditar, RecargoAtraso], [CreditoPersonal],
                "~/Views/Ayuda/Guias/Configuracion/_CreditoPersonal.cshtml", "configuracion-credito-plan", [],
                ["Views/ConfiguracionPago/CreditoPersonal_tw.cshtml", "Views/ConfiguracionPago/_CreditoAtraso.cshtml",
                 "Views/ConfiguracionPago/_CreditoAtrasoCambiar.cshtml", "Views/ConfiguracionPago/_CreditoDolares.cshtml",
                 "Views/ConfiguracionPago/_CreditoAcciones.cshtml", "wwwroot/js/credito-personal-config.js",
                 "Controllers/ConfiguracionPagoController.cs (CreditoPersonal, CrearVersionPunitorio)"],
                OtrosRecorridos: ["configuracion-credito-recargo", "configuracion-credito-limites", "configuracion-credito-perfil-agregar",
                    "configuracion-credito-perfil-cambiar", "configuracion-credito-referencias", "configuracion-credito-colores",
                    "configuracion-credito-atraso", "configuracion-credito-dolares", "configuracion-credito-dolares-plan",
                    "configuracion-credito-dolares-condiciones"]),
            new("configuracion-contrato-credito", Clave, "Mantener las plantillas del contrato de crédito",
                "El texto del contrato y del pagaré que se imprime en cada venta con crédito personal, y cuál se usa.",
                ["contrato", "plantilla de contrato", "pagare", "texto del contrato", "vendedor", "vigencia", "aplicar al impreso",
                 "desactivar plantilla", "plantilla en uso"],
                [ConfigEditar], [Contrato, PlantillasContrato, PlantillaContratoNueva, PlantillaContratoEditar],
                "~/Views/Ayuda/Guias/Configuracion/_ContratoCredito.cshtml", "configuracion-contrato-credito", [],
                ["Views/ConfiguracionContratoCredito/Index_tw.cshtml", "Views/PlantillaContratoCredito/Index.cshtml",
                 "Views/PlantillaContratoCredito/CreateEdit.cshtml", "Controllers/PlantillaContratoCreditoController.cs",
                 "Controllers/ConfiguracionContratoCreditoController.cs"],
                OtrosRecorridos: ["configuracion-contrato-plantilla", "configuracion-contrato-editar", "configuracion-contrato-activar",
                    "configuracion-contrato-aplicar"]),
            new("configuracion-credito-sin-confirmar", Clave, "Cancelar solas las ventas a crédito sin confirmar",
                "Cuántos días puede quedar sin terminar una venta a crédito antes de cancelarse y liberar el cupo del cliente.",
                ["vencimiento", "credito sin confirmar", "venta sin terminar", "cupo", "liberar cupo", "cancelar sola", "dias sin movimiento"],
                [ConfigEditar], [Vencimiento],
                "~/Views/Ayuda/Guias/Configuracion/_CreditoSinConfirmar.cshtml", "configuracion-credito-sin-confirmar", [],
                ["Views/VencimientoCreditos/Index_tw.cshtml", "Controllers/VencimientoCreditosController.cs"]),
            new("configuracion-mora", Clave, "Configurar la mora",
                "Cuándo se avisa que una cuota está por vencer, cuándo entra en mora y si el sistema revisa las cuotas solo.",
                ["mora", "atraso", "cuota vencida", "dias de gracia", "aviso de vencimiento", "acuerdo de pago", "revision automatica",
                 "proceso diario", "puntaje por mora"],
                [MoraConfigurar], [Mora],
                "~/Views/Ayuda/Guias/Configuracion/_Mora.cshtml", "configuracion-mora", [],
                ["Views/Mora/ConfiguracionExpandida.cshtml", "Controllers/MoraController.cs (ConfiguracionExpandida)"]),
            new("configuracion-recalcular-puntajes", Clave, "Recalcular los puntajes de los clientes",
                "Ver a cuántos clientes les cambiaría el puntaje de crédito y, si hace falta, guardar los nuevos.",
                ["puntaje", "puntajes", "scoring", "recalcular", "recalculo", "limite de credito", "aptitud"],
                [Puntajes], [RecalculoPuntajes],
                "~/Views/Ayuda/Guias/Configuracion/_RecalcularPuntajes.cshtml", "configuracion-recalcular-puntajes", [],
                ["Views/Mantenimiento/ScoringGlobal_tw.cshtml", "Controllers/MantenimientoController.cs"]),
            new("configuracion-datos-cliente", Clave, "Avisar cuándo revisar los datos de un cliente",
                "Cada cuántos días el sistema pide revisar la ficha de un cliente.",
                ["datos de cliente", "revisar datos", "datos desactualizados", "aviso", "ficha del cliente", "actualizar datos"],
                [ConfigEditar], [DatosCliente],
                "~/Views/Ayuda/Guias/Configuracion/_DatosCliente.cshtml", "configuracion-datos-cliente", [],
                ["Views/ConfiguracionCliente/Index_tw.cshtml", "wwwroot/js/configuracion-datos.js", "Controllers/ConfiguracionClienteController.cs"]),
            new("configuracion-prefijos", Clave, "Cambiar los prefijos de numeración",
                "Con qué letras empieza el número de cada documento: cotizaciones, ventas, créditos, facturas y más.",
                ["prefijo", "prefijos", "numeracion", "numero", "factura", "cotizacion", "venta", "orden de compra", "letras"],
                [ConfigEditar], [Prefijos],
                "~/Views/Ayuda/Guias/Configuracion/_Prefijos.cshtml", "configuracion-prefijos", [],
                ["Views/PrefijosNumeracion/Index_tw.cshtml", "wwwroot/js/configuracion-datos.js", "Controllers/PrefijosNumeracionController.cs"]),
            new("configuracion-empresa", Clave, "Cargar los datos de la empresa",
                "Los datos de quien vende, que salen en contratos, pagarés, recibos y presupuestos.",
                ["datos de la empresa", "empresa", "razon social", "cuit", "vendedor", "domicilio", "jurisdiccion", "vencimiento del pagare"],
                [DocPlantillas], [DocEmpresa],
                "~/Views/Ayuda/Guias/Configuracion/_Empresa.cshtml", "configuracion-doc-empresa", [],
                ["Views/DocumentosConfig/Empresa.cshtml", "Controllers/DocumentosConfigController.cs (Empresa)",
                 "Services/DocumentoConfiguracionService.cs (GuardarEmpresaAsync)"]),
            new("configuracion-documentos", Clave, "Configurar los documentos",
                "El texto de los contratos, pagarés, recibos y presupuestos, y cuándo se generan.",
                ["documentos", "plantillas", "reglas", "paquetes", "tipos de documento", "variables", "texto del documento",
                 "recibo", "presupuesto", "pagare", "contrato"],
                [DocPlantillas, DocReglas, DocTipos],
                [DocPlantillasLista, DocPlantillaEditar, DocReglasLista, DocReglaEditar, DocPaquetes, DocPaqueteEditar, DocTiposLista,
                 DocTipoEditar, DocVariables],
                "~/Views/Ayuda/Guias/Configuracion/_Documentos.cshtml", "configuracion-doc-regla-nueva", [],
                ["Views/DocumentosConfig/_Secciones.cshtml", "Views/DocumentosConfig/Plantillas.cshtml", "Views/DocumentosConfig/PlantillaEdit.cshtml",
                 "Views/DocumentosConfig/Reglas.cshtml", "Views/DocumentosConfig/ReglaEdit.cshtml", "Views/DocumentosConfig/PaqueteEdit.cshtml",
                 "Views/DocumentosConfig/TipoEdit.cshtml", "Views/DocumentosConfig/Empresa.cshtml", "Controllers/DocumentosConfigController.cs"],
                OtrosRecorridos: ["configuracion-doc-plantilla-nueva", "configuracion-doc-plantilla-editar", "configuracion-doc-plantilla-version",
                    "configuracion-doc-plantilla-activar", "configuracion-doc-regla-editar", "configuracion-doc-regla-activar",
                    "configuracion-doc-regla-eliminar", "configuracion-doc-paquete-nuevo", "configuracion-doc-paquete-editar",
                    "configuracion-doc-tipo-nuevo", "configuracion-doc-tipo-editar", "configuracion-doc-variables"])
        ];
    }
}
