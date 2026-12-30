namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías y recorridos de Configuración (Ventas y cobros, Créditos y mora, Datos y documentos; el Dólar tiene su propio módulo, «moneda»,
    /// y Calidad de datos queda fuera de esta tanda). <see cref="CatalogoAyuda"/> los junta con los demás módulos. Matriz y motivos de cada
    /// tarea sin recorrido: <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>.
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
        private static readonly PantallaAyuda DocVariables = new("DocumentosConfig", "Variables");

        private const string VistaBarraGuardado = "Views/ConfiguracionCliente/_BarraGuardado.cshtml";
        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos escribís y elegís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"configuracion-{nombre}\"]";

        public static readonly ModuloAyuda Modulo = new(Clave, "Configuración", "settings",
            "Cómo se configuran los medios de pago, los envíos, el crédito personal, la mora, los prefijos y los documentos.");

        // Las altas de Medios de pago y de Crédito personal se hacen en ventanas <dialog> modales: no llevan recorrido (ver cobertura.md).
        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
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
            new("configuracion-contrato-credito", "Crear una plantilla de contrato", Introduccion, PlantillasContrato, [ConfigVer],
                ["Views/PlantillaContratoCredito/Index.cshtml", "Views/PlantillaContratoCredito/CreateEdit.cshtml"],
                [
                    new(Ancla("contrato-nueva"), "Nueva plantilla", "Tocá «Nueva plantilla».", AccionPaso.Tocar),
                    new("#pl-panel-general", "Nombre y vigencia",
                        "Escribí el «Nombre de la plantilla» y desde cuándo se usa. «Vigente hasta» es opcional.",
                        AccionPaso.Completar, Pantalla: PlantillaContratoNueva),
                    new("#pl-tab-vendedor", "Datos del vendedor", "Abrí la pestaña «Vendedor».", AccionPaso.Tocar,
                        Pantalla: PlantillaContratoNueva),
                    new("#pl-panel-vendedor", "Quién vende",
                        "Completá los datos de quien vende. Salen en cada contrato hecho con esta plantilla.",
                        AccionPaso.Completar, Pantalla: PlantillaContratoNueva),
                    new("#pl-tab-contrato", "Texto del contrato", "Abrí la pestaña «Contrato».", AccionPaso.Tocar,
                        Pantalla: PlantillaContratoNueva),
                    new("#pl-panel-contrato", "El texto",
                        "Escribí el texto del contrato. Los botones de arriba agregan los datos que se completan solos. El del pagaré va en la pestaña «Pagaré».",
                        AccionPaso.Completar, Pantalla: PlantillaContratoNueva),
                    new(Ancla("contrato-guardar"), "Crear",
                        "Cuando estén los textos, tocá «Crear plantilla». El recorrido termina acá: guardás vos.",
                        Pantalla: PlantillaContratoNueva)
                ])
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("configuracion-medios-pago", Clave, "Cargar los medios de pago, las tarjetas y las cuotas",
                "Elegir qué medios se ofrecen en las ventas y, en las tarjetas, en cuántas cuotas y con qué recargo o descuento.",
                ["medios de pago", "tarjeta", "tarjeta de credito", "tarjeta de debito", "cuotas", "recargo", "descuento", "efectivo",
                 "transferencia", "mercado pago", "quitar tarjeta", "volver a usar", "eliminar medio"],
                [ConfigEditar], [MediosPago],
                "~/Views/Ayuda/Guias/Configuracion/_MediosPago.cshtml", null, [],
                ["Views/ConfiguracionPago/MediosPago_tw.cshtml", "Views/ConfiguracionPago/_MediosDialogos.cshtml",
                 "Views/ConfiguracionPago/_MediosPlanes.cshtml", "Views/ConfiguracionPago/_MediosQuitados.cshtml", "Helpers/MediosPagoUi.cs",
                 "wwwroot/js/configuracion-pagos.js", "Controllers/ConfiguracionPagoController.cs"]),
            new("configuracion-envios-armados", Clave, "Fijar los precios de envíos y armados",
                "Cuánto se le cobra al cliente por cada envío y armado, cuánto te cuesta y cuáles se ofrecen.",
                ["envio", "envios", "armado", "armados", "flete", "costo de envio", "precio de envio", "servicios"],
                [ConfigEditar], [Servicios],
                "~/Views/Ayuda/Guias/Configuracion/_EnviosArmados.cshtml", null, [],
                ["Views/ServiciosVenta/Index_tw.cshtml", "Controllers/ServiciosVentaController.cs", VistaBarraGuardado]),
            new("configuracion-rentabilidad", Clave, "Fijar los límites de margen",
                "Desde qué porcentaje un producto deja poca o mucha ganancia en el reporte de márgenes.",
                ["rentabilidad", "margen", "margenes", "ganancia", "margen bajo", "margen alto", "reporte de margenes"],
                [ConfigEditar], [Rentabilidad],
                "~/Views/Ayuda/Guias/Configuracion/_Rentabilidad.cshtml", null, [],
                ["Views/ConfiguracionRentabilidad/Index_tw.cshtml", "Controllers/ConfiguracionRentabilidadController.cs"]),
            new("configuracion-credito-personal", Clave, "Configurar el crédito personal",
                "Planes de cuotas, recargo general y gastos, límites por puntaje, perfiles, referencias y el recargo por atraso.",
                ["credito personal", "planes", "plan de cuotas", "recargo", "gastos administrativos", "limite de credito", "puntaje",
                 "perfiles", "referencias", "recargo por atraso", "punitorio", "creditos en dolares", "cuotas sin recargo"],
                [ConfigEditar, RecargoAtraso], [CreditoPersonal],
                "~/Views/Ayuda/Guias/Configuracion/_CreditoPersonal.cshtml", null, [],
                ["Views/ConfiguracionPago/CreditoPersonal_tw.cshtml", "Views/ConfiguracionPago/_CreditoAtraso.cshtml",
                 "Views/ConfiguracionPago/_CreditoAtrasoCambiar.cshtml", "Views/ConfiguracionPago/_CreditoDolares.cshtml",
                 "Views/ConfiguracionPago/_CreditoAcciones.cshtml", "wwwroot/js/credito-personal-config.js",
                 "Controllers/ConfiguracionPagoController.cs (CreditoPersonal, CrearVersionPunitorio)"]),
            new("configuracion-contrato-credito", Clave, "Mantener las plantillas del contrato de crédito",
                "El texto del contrato y del pagaré que se imprime en cada venta con crédito personal, y cuál se usa.",
                ["contrato", "plantilla de contrato", "pagare", "texto del contrato", "vendedor", "vigencia", "aplicar al impreso",
                 "desactivar plantilla", "plantilla en uso"],
                [ConfigEditar], [Contrato, PlantillasContrato, PlantillaContratoNueva, PlantillaContratoEditar],
                "~/Views/Ayuda/Guias/Configuracion/_ContratoCredito.cshtml", "configuracion-contrato-credito", [],
                ["Views/ConfiguracionContratoCredito/Index_tw.cshtml", "Views/PlantillaContratoCredito/Index.cshtml",
                 "Views/PlantillaContratoCredito/CreateEdit.cshtml", "Controllers/PlantillaContratoCreditoController.cs",
                 "Controllers/ConfiguracionContratoCreditoController.cs"]),
            new("configuracion-credito-sin-confirmar", Clave, "Cancelar solas las ventas a crédito sin confirmar",
                "Cuántos días puede quedar sin terminar una venta a crédito antes de cancelarse y liberar el cupo del cliente.",
                ["vencimiento", "credito sin confirmar", "venta sin terminar", "cupo", "liberar cupo", "cancelar sola", "dias sin movimiento"],
                [ConfigEditar], [Vencimiento],
                "~/Views/Ayuda/Guias/Configuracion/_CreditoSinConfirmar.cshtml", null, [],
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
                "~/Views/Ayuda/Guias/Configuracion/_RecalcularPuntajes.cshtml", null, [],
                ["Views/Mantenimiento/ScoringGlobal_tw.cshtml", "Controllers/MantenimientoController.cs"]),
            new("configuracion-datos-cliente", Clave, "Avisar cuándo revisar los datos de un cliente",
                "Cada cuántos días el sistema pide revisar la ficha de un cliente.",
                ["datos de cliente", "revisar datos", "datos desactualizados", "aviso", "ficha del cliente", "actualizar datos"],
                [ConfigEditar], [DatosCliente],
                "~/Views/Ayuda/Guias/Configuracion/_DatosCliente.cshtml", null, [],
                ["Views/ConfiguracionCliente/Index_tw.cshtml", "wwwroot/js/configuracion-datos.js", "Controllers/ConfiguracionClienteController.cs"]),
            new("configuracion-prefijos", Clave, "Cambiar los prefijos de numeración",
                "Con qué letras empieza el número de cada documento: cotizaciones, ventas, créditos, facturas y más.",
                ["prefijo", "prefijos", "numeracion", "numero", "factura", "cotizacion", "venta", "orden de compra", "letras"],
                [ConfigEditar], [Prefijos],
                "~/Views/Ayuda/Guias/Configuracion/_Prefijos.cshtml", null, [],
                ["Views/PrefijosNumeracion/Index_tw.cshtml", "wwwroot/js/configuracion-datos.js", "Controllers/PrefijosNumeracionController.cs"]),
            new("configuracion-documentos", Clave, "Configurar los documentos",
                "El texto de los contratos, pagarés, recibos y presupuestos, cuándo se generan y los datos de la empresa.",
                ["documentos", "plantillas", "reglas", "paquetes", "tipos de documento", "datos de la empresa", "variables", "texto del documento",
                 "recibo", "presupuesto", "pagare", "contrato"],
                [DocPlantillas, DocReglas, DocTipos],
                [DocPlantillasLista, DocPlantillaEditar, DocReglasLista, DocReglaEditar, DocPaquetes, DocPaqueteEditar, DocTiposLista,
                 DocTipoEditar, DocEmpresa, DocVariables],
                "~/Views/Ayuda/Guias/Configuracion/_Documentos.cshtml", null, [],
                ["Views/DocumentosConfig/_Secciones.cshtml", "Views/DocumentosConfig/Plantillas.cshtml", "Views/DocumentosConfig/PlantillaEdit.cshtml",
                 "Views/DocumentosConfig/Reglas.cshtml", "Views/DocumentosConfig/ReglaEdit.cshtml", "Views/DocumentosConfig/PaqueteEdit.cshtml",
                 "Views/DocumentosConfig/TipoEdit.cshtml", "Views/DocumentosConfig/Empresa.cshtml", "Controllers/DocumentosConfigController.cs"])
        ];
    }
}
