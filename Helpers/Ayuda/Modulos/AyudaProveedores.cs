namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías y recorridos de Proveedores y compras: proveedores, órdenes de compra, recepción de mercadería, Cuentas por pagar y Tesorería
    /// (las cuatro pestañas del módulo). <see cref="CatalogoAyuda"/> los junta con los demás módulos. Matriz y motivos de cada tarea sin
    /// recorrido: <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>.
    /// </summary>
    internal static class AyudaProveedores
    {
        public const string Clave = "proveedores";

        private static readonly PermisoAyuda ProveedoresVer = new("proveedores", "view");
        private static readonly PermisoAyuda ProveedoresCrear = new("proveedores", "create");
        private static readonly PermisoAyuda ProveedoresEditar = new("proveedores", "update");
        private static readonly PermisoAyuda ComprasVer = new("ordenescompra", "view");
        private static readonly PermisoAyuda ComprasCrear = new("ordenescompra", "create");
        private static readonly PermisoAyuda ComprasEditar = new("ordenescompra", "update");
        private static readonly PermisoAyuda ComprasRecibir = new("ordenescompra", "receive");
        private static readonly PermisoAyuda CuentasVer = new("cuentasporpagar", "view");
        private static readonly PermisoAyuda CuentasComprobantes = new("cuentasporpagar", "createinvoice");
        private static readonly PermisoAyuda CuentasPagar = new("cuentasporpagar", "pay");
        private static readonly PermisoAyuda CuentasAnular = new("cuentasporpagar", "cancel");
        private static readonly PermisoAyuda TesoreriaVer = new("tesoreria", "view");
        private static readonly PermisoAyuda TesoreriaConfigurar = new("tesoreria", "configure");

        private static readonly PantallaAyuda ProveedorIndex = new("Proveedor", "Index");
        private static readonly PantallaAyuda ProveedorDetails = new("Proveedor", "Details");
        private static readonly PantallaAyuda OrdenCompraIndex = new("OrdenCompra", "Index");
        private static readonly PantallaAyuda OrdenCompraCreate = new("OrdenCompra", "Create");
        private static readonly PantallaAyuda OrdenCompraEdit = new("OrdenCompra", "Edit");
        private static readonly PantallaAyuda OrdenCompraDetails = new("OrdenCompra", "Details");
        private static readonly PantallaAyuda CuentasIndex = new("CuentaPorPagar", "Index");
        private static readonly PantallaAyuda CuentasCrear = new("CuentaPorPagar", "Crear");
        private static readonly PantallaAyuda CuentasPagarPantalla = new("CuentaPorPagar", "Pagar");
        private static readonly PantallaAyuda CuentasDetalle = new("CuentaPorPagar", "Detalle");
        private static readonly PantallaAyuda CuentasPago = new("CuentaPorPagar", "Pago");
        private static readonly PantallaAyuda CuentasAnticipar = new("CuentaPorPagar", "Anticipar");
        private static readonly PantallaAyuda CuentasAnticipo = new("CuentaPorPagar", "Anticipo");
        private static readonly PantallaAyuda CuentasAplicarAnticipo = new("CuentaPorPagar", "AplicarAnticipo");
        private static readonly PantallaAyuda CuentasImputarNotaCredito = new("CuentaPorPagar", "ImputarNotaCredito");
        private static readonly PantallaAyuda CuentasEstadoCuenta = new("CuentaPorPagar", "EstadoCuenta");
        private static readonly PantallaAyuda CuentasAntiguedad = new("CuentaPorPagar", "Antiguedad");
        private static readonly PantallaAyuda TesoreriaIndex = new("Tesoreria", "Index");
        private static readonly PantallaAyuda TesoreriaCrear = new("Tesoreria", "Crear");
        private static readonly PantallaAyuda TesoreriaEditar = new("Tesoreria", "Editar");

        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"{nombre}\"]";

        public static readonly ModuloAyuda Modulo = new(Clave, "Proveedores y compras", "local_shipping",
            "Cómo cargar un proveedor, hacerle una orden de compra, recibir la mercadería, registrar sus facturas, pagarle y saber de dónde salió la plata.");

        // Todos empiezan en un listado sin id: la ficha de la orden y el pago necesitan saber de qué orden o de qué factura se trata.
        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            new("proveedores-cargar", "Cargar un proveedor", Introduccion, ProveedorIndex, [ProveedoresVer],
                ["Views/Proveedor/Index_tw.cshtml", "Views/Proveedor/_ProveedorModales.cshtml", "Views/Proveedor/_ProveedorFormFields.cshtml"],
                [
                    new(Ancla("proveedores-nuevo"), "Nuevo proveedor", "Tocá «Nuevo proveedor». Se abre un panel con sus datos.", AccionPaso.Tocar),
                    new(Ancla("proveedores-datos"), "Los datos principales",
                        "Escribí la «Razón social» y el «CUIT», que son obligatorios: el CUIT va con sus 11 dígitos, sin guiones. Si los tenés, sumá el teléfono y el email.",
                        AccionPaso.Completar),
                    new(Ancla("proveedores-mas-datos"), "Lo demás, si querés",
                        "«Dirección», «Qué le compramos» y «Más datos y notas» se abren tocándolos. Son opcionales y los podés completar después."),
                    new(Ancla("proveedores-guardar-nuevo"), "Guardar",
                        "Cuando esté todo, tocá «Guardar proveedor». El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [ProveedoresCrear]),
            new("orden-de-compra", "Hacer una orden de compra", Introduccion, OrdenCompraIndex, [ComprasVer],
                ["Views/OrdenCompra/Index_tw.cshtml", "Views/OrdenCompra/Create_tw.cshtml"],
                [
                    new(Ancla("compras-nueva"), "Nueva orden",
                        "Tocá «Nueva orden». También está en la ficha del proveedor, con el proveedor ya elegido.", AccionPaso.Tocar),
                    new(Ancla("compras-proveedor"), "Proveedor y fechas",
                        "Elegí el proveedor. La «Fecha de emisión» es hoy; si sabés cuándo llega, poné la «Entrega estimada».",
                        AccionPaso.Completar, Pantalla: OrdenCompraCreate),
                    new(Ancla("compras-enviada"), "¿Ya se la mandaste?",
                        "Si ya se la mandaste al proveedor, marcá «Ya se la mandé al proveedor» y la orden nace Enviada. Si no, queda en Borrador.",
                        AccionPaso.Completar, Pantalla: OrdenCompraCreate),
                    new(Ancla("compras-agregar"), "Productos",
                        "Buscá cada producto por nombre o código, poné la cantidad y el precio, y tocá «Agregar producto». Repetilo con cada uno.",
                        AccionPaso.Completar, Pantalla: OrdenCompraCreate),
                    new(Ancla("compras-total"), "Total y descuento",
                        "El total se calcula solo y los precios ya incluyen IVA. Si te hicieron un descuento, abrí «Descuento» y escribilo en pesos.",
                        AccionPaso.Completar, Pantalla: OrdenCompraCreate),
                    new(Ancla("compras-guardar"), "Guardar",
                        "Cuando esté todo, tocá «Guardar orden». El recorrido termina acá: guardás vos.", Pantalla: OrdenCompraCreate)
                ]),
            new("recibir-mercaderia", "Recibir la mercadería de una orden", Introduccion, OrdenCompraIndex, [ComprasVer],
                ["Views/OrdenCompra/Index_tw.cshtml", "Views/OrdenCompra/_OrdenCompraFila.cshtml", "Views/OrdenCompra/Details_tw.cshtml"],
                [
                    new(Ancla("compras-buscar"), "Buscá la orden",
                        "Si hay muchas, buscá la orden por número o por proveedor.", AccionPaso.Completar),
                    new(Ancla("compras-recibir"), "Recibir mercadería",
                        "Tocá «Recibir mercadería» en la orden que llegó. Lo tienen las órdenes confirmadas o en tránsito.", AccionPaso.Tocar),
                    // Desde la fila, la ficha abre la recepción sola (#recibir) y el botón se oculta: el paso se saltea.
                    new("#btn-recibir", "Abrí la recepción", "Tocá «Recibir mercadería» para cargar lo que llegó.",
                        AccionPaso.Tocar, Opcional: true, Pantalla: OrdenCompraDetails),
                    new(Ancla("compras-recibo-ahora"), "Lo que llegó",
                        "En «Recibo ahora», escribí cuántas unidades llegaron de cada producto, en números enteros. Lo que ya llegó entero dice «Completo».",
                        AccionPaso.Completar, Pantalla: OrdenCompraDetails),
                    new("#btn-recibir-todo", "Si llegó todo",
                        "«Recibir todo lo que falta» completa todas las filas de una vez.", AccionPaso.Completar, Pantalla: OrdenCompraDetails),
                    new(Ancla("compras-recepcion-resumen"), "Lo que recibís",
                        "Acá ves las unidades que recibís y las que «Siguen faltando». Si falta algo, la orden queda «En tránsito» y el resto lo recibís después.",
                        Pantalla: OrdenCompraDetails),
                    new("#btn-confirmar", "Confirmar",
                        "Cuando esté todo, tocá «Confirmar recepción». El stock entra en ese momento y no se deshace. El recorrido termina acá: confirmás vos.",
                        Pantalla: OrdenCompraDetails)
                ]),
            new("proveedores-registrar-pago", "Registrar un pago a un proveedor", Introduccion, CuentasIndex, [CuentasVer],
                ["Views/CuentaPorPagar/Index_tw.cshtml", "Views/CuentaPorPagar/Pagar_tw.cshtml"],
                [
                    new(Ancla("proveedores-cuentas-buscar"), "Buscá la factura",
                        "Si son muchas, buscala por su número. «Más filtros» te deja elegir el proveedor.", AccionPaso.Completar),
                    new(Ancla("proveedores-pagar"), "Pagar",
                        "Tocá «Pagar» en la factura que vas a pagar. Lo tienen las que tienen saldo.", AccionPaso.Tocar),
                    new(Ancla("proveedores-pago-facturas"), "Qué facturas pagás",
                        "La factura que elegiste ya viene con su saldo. Si le pagás una parte, escribí cuánto; también podés marcar «Pagar el saldo» en otras del mismo proveedor.",
                        AccionPaso.Completar, Pantalla: CuentasPagarPantalla),
                    new(Ancla("proveedores-pago-medio"), "Medio",
                        "Elegí cómo le pagás: «Efectivo», «Transferencia», «Cheque» u «Otro».", AccionPaso.Completar, Pantalla: CuentasPagarPantalla),
                    new(Ancla("proveedores-pago-origen"), "Origen de los fondos",
                        "Elegí la cuenta o caja de Tesorería de la que sale la plata. No descuenta nada de la caja de ventas.",
                        AccionPaso.Completar, Pantalla: CuentasPagarPantalla),
                    new(Ancla("proveedores-pago-fecha"), "Fecha y referencia",
                        "Revisá la «Fecha del pago». En «Referencia (opcional)» podés anotar el número de transferencia, de recibo o de cheque.",
                        AccionPaso.Completar, Pantalla: CuentasPagarPantalla),
                    new(Ancla("proveedores-pago-registrar"), "Registrar",
                        "«Total del pago» es la suma de lo que le pagás a cada factura. Cuando esté todo, tocá «Registrar pago». El recorrido termina acá: registrás vos.",
                        Pantalla: CuentasPagarPantalla)
                ])
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("cargar-un-proveedor", Clave, "Cargar y consultar un proveedor",
                "Qué datos pide, qué muestra su ficha (lo que le debés, sus órdenes y sus productos) y cómo dejar de usarlo.",
                ["proveedor", "proveedores", "alta", "nuevo", "cuit", "razon social", "ficha", "le debes", "deuda", "inactivo", "eliminar", "baja"],
                [ProveedoresVer, ProveedoresCrear, ProveedoresEditar],
                [ProveedorIndex, ProveedorDetails],
                "~/Views/Ayuda/Guias/Proveedores/_CargarUnProveedor.cshtml",
                "proveedores-cargar",
                [new("proveedores/cargar-un-proveedor/listado", "Pantalla Proveedores, con el buscador, el botón para cargar uno nuevo y la lista")],
                ["docs/cierre-final/decisiones-cierre-integral.md (Q-41: D7 y D11)", "Services/ProveedorService.cs", "Controllers/ProveedorController.cs"]),
            new("orden-de-compra", Clave, "Hacer una orden de compra y seguirla",
                "Los estados de una orden, cómo se arma, cómo avanza y cuándo se puede editar, cancelar o eliminar.",
                ["orden", "ordenes", "compra", "compras", "pedido", "pedir", "estado", "borrador", "enviada", "confirmada", "transito", "cancelar", "vencida"],
                [ComprasVer, ComprasCrear, ComprasEditar],
                [OrdenCompraIndex, OrdenCompraCreate, OrdenCompraEdit, OrdenCompraDetails, ProveedorDetails],
                "~/Views/Ayuda/Guias/Compras/_OrdenDeCompra.cshtml",
                "orden-de-compra",
                [new("proveedores/orden-de-compra/listado", "Pantalla Órdenes de compra, con el buscador, los filtros y las órdenes con su estado")],
                ["docs/cierre-final/decisiones-cierre-integral.md (Q-41: D2, D3 y D6)", "Helpers/OrdenCompraTransiciones.cs", "Helpers/OrdenCompraUiHelper.cs",
                 "Services/OrdenCompraService.cs", "Views/OrdenCompra/Create_tw.cshtml"]),
            new("recibir-mercaderia", Clave, "Recibir la mercadería de una orden",
                "Cómo registrar lo que llegó, qué pasa con el stock y con la orden si llega una parte, y cuándo se registra la factura.",
                ["recibir", "recepcion", "mercaderia", "llego", "stock", "ingreso", "parcial", "completo", "factura"],
                [ComprasRecibir],
                [OrdenCompraIndex, OrdenCompraDetails],
                "~/Views/Ayuda/Guias/Compras/_RecibirMercaderia.cshtml",
                "recibir-mercaderia",
                [],
                ["Services/OrdenCompraService.cs (RecepcionarAsync)", "Views/OrdenCompra/Details_tw.cshtml", "wwwroot/js/ordencompra-details.js"]),
            new("proveedores-registrar-comprobante", Clave, "Registrar la factura o un comprobante del proveedor",
                "Cargar la factura, la nota de débito o la nota de crédito tal como te la dio el proveedor, para llevar lo que le debés.",
                ["factura", "comprobante", "nota de debito", "nota de credito", "neto", "iva", "vencimiento", "registrar factura", "cargar factura",
                 "cuentas por pagar"],
                [CuentasComprobantes],
                [CuentasCrear, CuentasIndex, OrdenCompraDetails],
                "~/Views/Ayuda/Guias/Proveedores/_RegistrarComprobante.cshtml",
                null,
                [],
                ["Views/CuentaPorPagar/Crear_tw.cshtml", "wwwroot/js/cuenta-por-pagar-comprobante.js", "Controllers/CuentaPorPagarController.cs (Crear)",
                 "Services/CuentaPorPagarService.cs (RegistrarComprobanteAsync)"]),
            new("proveedores-registrar-pago", Clave, "Pagarle a un proveedor",
                "Registrar un pago, elegir a qué facturas corresponde y de qué origen de fondos sale la plata.",
                ["pago", "pagar", "pagarle", "proveedor", "factura", "saldo", "transferencia", "cheque", "efectivo", "origen de fondos",
                 "imputar", "cuentas por pagar"],
                [CuentasPagar],
                [CuentasPagarPantalla, CuentasIndex, CuentasDetalle, CuentasEstadoCuenta],
                "~/Views/Ayuda/Guias/Proveedores/_RegistrarPago.cshtml",
                "proveedores-registrar-pago",
                [],
                ["Views/CuentaPorPagar/Pagar_tw.cshtml", "Views/CuentaPorPagar/_CxpImputacion.cshtml", "wwwroot/js/cuenta-por-pagar-imputacion.js",
                 "Controllers/CuentaPorPagarController.cs (Pagar)", "Services/CuentaPorPagarService.cs (RegistrarPagoAsync)"]),
            new("proveedores-anticipos-notas-credito", Clave, "Anticipos y notas de crédito del proveedor",
                "Adelantarle plata a un proveedor, cargar una nota de crédito y aplicarlas a sus facturas.",
                ["anticipo", "adelanto", "adelantar", "seña", "nota de credito", "saldo a favor", "aplicar", "imputar", "descuento", "devolucion"],
                [CuentasPagar],
                [CuentasAnticipar, CuentasAnticipo, CuentasAplicarAnticipo, CuentasImputarNotaCredito, CuentasEstadoCuenta],
                "~/Views/Ayuda/Guias/Proveedores/_AnticiposYNotasDeCredito.cshtml",
                null,
                [],
                ["Views/CuentaPorPagar/Anticipar_tw.cshtml", "Views/CuentaPorPagar/Anticipo_tw.cshtml", "Views/CuentaPorPagar/AplicarAnticipo_tw.cshtml",
                 "Views/CuentaPorPagar/ImputarNotaCredito_tw.cshtml", "Services/CuentaPorPagarService.cs",
                 "TheBuryProyect.Tests/Integration/AyudaModulosEjemplosTests.cs (el ejemplo)"]),
            new("proveedores-anular", Clave, "Anular un comprobante, un pago o un anticipo",
                "Corregir un error en Cuentas por pagar: nada se borra, se anula con un motivo y queda en la historia.",
                ["anular", "anulacion", "error", "equivocado", "borrar", "corregir", "motivo", "deshacer pago", "anular factura"],
                [CuentasAnular],
                [CuentasDetalle, CuentasPago, CuentasAnticipo],
                "~/Views/Ayuda/Guias/Proveedores/_Anular.cshtml",
                null,
                [],
                ["Views/CuentaPorPagar/_CxpAnular.cshtml", "Views/CuentaPorPagar/Detalle_tw.cshtml", "Views/CuentaPorPagar/Pago_tw.cshtml",
                 "Views/CuentaPorPagar/Anticipo_tw.cshtml", "Services/CuentaPorPagarService.cs"]),
            new("proveedores-cuenta-corriente", Clave, "Ver lo que le debés a cada proveedor",
                "La lista de Cuentas por pagar, la cuenta corriente de un proveedor y la antigüedad de la deuda.",
                ["deuda", "debo", "le debes", "saldo", "cuenta corriente", "cuentas por pagar", "vencido", "vencidos", "antiguedad",
                 "por pagar", "estado de cuenta"],
                [CuentasVer],
                [CuentasIndex, CuentasEstadoCuenta, CuentasAntiguedad],
                "~/Views/Ayuda/Guias/Proveedores/_CuentaCorriente.cshtml",
                null,
                [],
                ["Views/CuentaPorPagar/Index_tw.cshtml", "Views/CuentaPorPagar/EstadoCuenta_tw.cshtml", "Views/CuentaPorPagar/Antiguedad_tw.cshtml",
                 "Services/CuentaPorPagarService.cs"]),
            new("proveedores-tesoreria", Clave, "De dónde salió la plata: Tesorería",
                "Cuánto salió de cada origen de fondos en un período, y en qué se diferencia Tesorería de la caja de ventas.",
                ["tesoreria", "origen", "origen de fondos", "banco", "efectivo", "egresos", "periodo", "de donde salio", "resumen"],
                [TesoreriaVer],
                [TesoreriaIndex],
                "~/Views/Ayuda/Guias/Proveedores/_Tesoreria.cshtml",
                null,
                [],
                ["Views/Tesoreria/Index_tw.cshtml", "Services/TesoreriaService.cs (ObtenerResumenAsync)",
                 "TheBuryProyect.Tests/Integration/AyudaModulosEjemplosTests.cs (el ejemplo)"]),
            // Aparte de la anterior: quien solo ve Tesorería no tiene los botones de configurar (CuentaPorPagarHttpTests lo comprueba en el HTML).
            new("proveedores-origenes-fondos", Clave, "Cargar o cambiar un origen de fondos",
                "Crear la cuenta o la caja de la que sale la plata para pagar, cambiarla, desactivarla o eliminarla.",
                ["origen de fondos", "nuevo origen", "banco", "cuenta bancaria", "efectivo", "codigo", "desactivar", "eliminar", "tesoreria"],
                [TesoreriaConfigurar],
                [TesoreriaIndex, TesoreriaCrear, TesoreriaEditar],
                "~/Views/Ayuda/Guias/Proveedores/_OrigenesDeFondos.cshtml",
                null,
                [],
                ["Views/Tesoreria/Index_tw.cshtml", "Views/Tesoreria/Form_tw.cshtml", "Controllers/TesoreriaController.cs",
                 "Services/TesoreriaService.cs (GuardarOrigenAsync, EliminarOrigenAsync)"])
        ];
    }
}
