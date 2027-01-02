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
        private static readonly PermisoAyuda ProveedoresEliminar = new("proveedores", "delete");
        // B-6: ver los cheques vigentes de la ficha y anularlos («Anular» del módulo de cheques).
        private static readonly PermisoAyuda ChequesVer = new("cheques", "view");
        private static readonly PermisoAyuda ChequesAnular = new("cheques", "cancel");
        private static readonly PermisoAyuda ComprasVer = new("ordenescompra", "view");
        private static readonly PermisoAyuda ComprasCrear = new("ordenescompra", "create");
        private static readonly PermisoAyuda ComprasEditar = new("ordenescompra", "update");
        private static readonly PermisoAyuda ComprasRecibir = new("ordenescompra", "receive");
        private static readonly PermisoAyuda ComprasCancelar = new("ordenescompra", "cancel");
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
        private static readonly PantallaAyuda OrdenCompraDelete = new("OrdenCompra", "Delete");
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

        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"{nombre}\"]";

        private const string VistaProveedores = "Views/Proveedor/Index_tw.cshtml";
        private const string VistaProveedoresFilas = "Views/Proveedor/_ProveedoresResultados.cshtml";
        private const string VistaProveedorFicha = "Views/Proveedor/Details_tw.cshtml";
        private const string VistaProveedorContexto = "Views/Shared/_ProveedorContexto.cshtml";
        private const string VistaOrdenes = "Views/OrdenCompra/Index_tw.cshtml";
        private const string VistaOrdenesResultados = "Views/OrdenCompra/_OrdenesResultados.cshtml";
        private const string VistaOrdenFila = "Views/OrdenCompra/_OrdenCompraFila.cshtml";
        private const string VistaCuentas = "Views/CuentaPorPagar/Index_tw.cshtml";
        // La tabla, los filtros rápidos y el conteo del listado: la región que reemplaza la búsqueda en vivo.
        private const string VistaCuentasResultados = "Views/CuentaPorPagar/_CxpResultados.cshtml";
        private const string VistaEstadoCuenta = "Views/CuentaPorPagar/EstadoCuenta_tw.cshtml";
        private const string VistaAnular = "Views/CuentaPorPagar/_CxpAnular.cshtml";
        private const string VistaImputacion = "Views/CuentaPorPagar/_CxpImputacion.cshtml";
        // Tanda 3: «Registrar pago» en sus dos modos (Pagar_tw y Anticipar_tw) comparte el encabezado y «Cómo pagás»; usar una nota de
        // crédito o un adelanto es una sola vista.
        private const string VistaPagoEncabezado = "Views/CuentaPorPagar/_PagoEncabezado.cshtml";
        private const string VistaPagoComoPagas = "Views/CuentaPorPagar/_PagoComoPagas.cshtml";
        private const string VistaUsarSaldo = "Views/CuentaPorPagar/_UsarSaldoAFavor.cshtml";
        // Tanda 7: «Pagos hechos» (Tesoreria/Index) con su lista y, en «Más › Cuentas de pago», la ventana de las cuentas; crear y editar una
        // cuenta es otra ventana encima (_NuevoOrigenDialogo, la misma que «Crear otra cuenta» del pago).
        private const string VistaTesoreria = "Views/Tesoreria/Index_tw.cshtml";
        private const string VistaPagosHechos = "Views/Tesoreria/_PagosHechosResultados.cshtml";
        private const string VistaCuenta = "Views/Tesoreria/_NuevoOrigenDialogo.cshtml";

        // Pasos comunes: la ficha y la cuenta corriente de un proveedor se abren desde el listado (necesitan su id).
        private static readonly PasoRecorrido BuscarProveedor =
            new("#filtro-buscar", "Buscá el proveedor", "Escribí parte del nombre, el CUIT, el contacto o el teléfono: la lista se achica mientras escribís.",
                AccionPaso.Completar);

        private static readonly PasoRecorrido VerProveedor =
            new(Ancla("proveedores-ver"), "Abrí su ficha", "Tocá «Ver» en la fila del proveedor.", AccionPaso.Tocar);

        private static readonly PasoRecorrido MasDelProveedor =
            new("[data-proveedor-acciones]", "Más acciones", "Tocá «Más», arriba a la derecha de la ficha.", AccionPaso.Tocar,
                Pantalla: ProveedorDetails);

        private static readonly PasoRecorrido VerCuentaCorriente =
            new(Ancla("proveedores-tab-cuenta"), "Su cuenta corriente", "Tocá la pestaña «Cuenta corriente», arriba de la ficha.",
                AccionPaso.Tocar, Pantalla: ProveedorDetails);

        private static readonly PasoRecorrido MasDeLaFila =
            new(Ancla("proveedores-mas"), "Más", "Tocá «Más» en la fila del proveedor.", AccionPaso.Tocar);

        private static readonly PasoRecorrido EditarDesdeLaFila =
            new(Ancla("proveedores-editar"), "Editar datos", "Tocá «Editar datos». Se abre el panel con sus datos.", AccionPaso.Tocar);

        private static readonly PasoRecorrido GuardarProveedor =
            new(Ancla("proveedores-guardar-editar"), "Guardar", "Tocá «Guardar cambios». El recorrido termina acá: guardás vos.");

        private static readonly PasoRecorrido MotivoAnulacion =
            new(Ancla("proveedores-anular-motivo"), "El motivo",
                "Escribí el «Motivo de la anulación». Es obligatorio y queda en la historia.", AccionPaso.Completar);

        private static readonly PasoRecorrido ConfirmarAnulacion =
            new(Ancla("proveedores-anular-confirmar"), "Confirmar",
                "Tocá «Confirmar anulación». Nada se borra: queda como anulado, con tu motivo, y no se deshace. El recorrido termina acá: lo confirmás vos.");

        // Las cuentas de pago se abren desde «Más» de «Pagos hechos».
        private static readonly PasoRecorrido MasDePagosHechos =
            new(Ancla("tesoreria-mas"), "Más", "Tocá «Más», al lado de la búsqueda.", AccionPaso.Tocar);

        private static readonly PasoRecorrido AbrirCuentas =
            new(Ancla("tesoreria-catalogo"), "Cuentas de pago", "Tocá «Cuentas de pago». Se abre la lista de las cuentas.", AccionPaso.Tocar);

        private static readonly PasoRecorrido BuscarCuenta =
            new(Ancla("tesoreria-cuentas"), "Las cuentas",
                "Cada cuenta con su tipo, si está «Activa» y cuántos movimientos tiene. Buscá la que vas a cambiar.");

        private static readonly PasoRecorrido EditarCuenta =
            new(Ancla("tesoreria-editar"), "Editar", "Tocá «Editar» en la fila de la cuenta. Se abre una ventana con sus datos.", AccionPaso.Tocar);

        private static readonly PasoRecorrido GuardarCuenta =
            new(Ancla("tesoreria-guardar"), "Guardar", "Tocá «Guardar». El recorrido termina acá: guardás vos.");

        public static readonly ModuloAyuda Modulo = new(Clave, "Proveedores y compras", "local_shipping",
            "Cómo cargar un proveedor, hacerle una orden de compra, recibir la mercadería, registrar sus facturas, pagarle y saber de dónde salió la plata.");

        // Todos empiezan en un listado sin id: la ficha de la orden y el pago necesitan saber de qué orden o de qué factura se trata.
        // Cada función de cobertura.md (sección 8) tiene el suyo, salvo las planillas de proveedores (fuera de esta tanda).
        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            new("proveedores-cargar", "Cargar un proveedor", Introduccion, ProveedorIndex, [ProveedoresVer],
                ["Views/Proveedor/Index_tw.cshtml", "Views/Proveedor/_ProveedoresResultados.cshtml", "Views/Proveedor/_ProveedorModales.cshtml",
                 "Views/Proveedor/_ProveedorFormFields.cshtml"],
                [
                    new(Ancla("proveedores-nuevo"), "Nuevo proveedor", "Tocá «Nuevo proveedor». Se abre un panel con sus datos.", AccionPaso.Tocar),
                    new(Ancla("proveedores-datos"), "Los datos principales",
                        "Escribí la «Razón social» y el «CUIT», que son obligatorios: el CUIT va con sus 11 dígitos, sin guiones. Si los tenés, sumá la persona de contacto, el teléfono y el email.",
                        AccionPaso.Completar),
                    new(Ancla("proveedores-mas-datos"), "Lo demás, si querés",
                        "«Dirección», «Qué le compramos» y «Más datos y notas» se abren tocándolos. Son opcionales y los podés completar después."),
                    new(Ancla("proveedores-guardar-nuevo"), "Guardar",
                        "Cuando esté todo, tocá «Guardar proveedor»: se abre su ficha. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [ProveedoresCrear]),
            new("orden-de-compra", "Hacer una orden de compra", Introduccion, OrdenCompraIndex, [ComprasVer],
                ["Views/OrdenCompra/Index_tw.cshtml", "Views/OrdenCompra/Create_tw.cshtml"],
                [
                    new(Ancla("compras-nueva"), "Nueva orden",
                        "Tocá «Nueva orden». También está en la ficha del proveedor, con el proveedor ya elegido.", AccionPaso.Tocar),
                    new(Ancla("compras-proveedor"), "Proveedor y fechas",
                        "Escribí parte del nombre, el CUIT o el contacto del proveedor y elegilo de la lista. La «Fecha de emisión» es hoy; si sabés cuándo llega, poné la «Entrega estimada».",
                        AccionPaso.Completar, Pantalla: OrdenCompraCreate),
                    new(Ancla("compras-agregar"), "Productos",
                        "Buscá cada producto por nombre o código, poné la cantidad y el precio, y tocá «Agregar producto». Después los podés corregir en la fila.",
                        AccionPaso.Completar, Pantalla: OrdenCompraCreate),
                    new(Ancla("compras-total"), "Total",
                        "El total se calcula solo y los precios ya incluyen IVA.",
                        Pantalla: OrdenCompraCreate),
                    new(Ancla("compras-descuento"), "Descuento y observaciones",
                        "Si te hicieron un descuento, abrí «Descuento» y escribilo en pesos. En «Observaciones» van las notas. Los dos son opcionales.",
                        AccionPaso.Completar, Pantalla: OrdenCompraCreate),
                    new(Ancla("compras-enviada"), "¿Ya se la mandaste?",
                        "Si ya se la mandaste al proveedor, marcá «Ya se la mandé al proveedor» y la orden nace Enviada. Si no, queda en Borrador.",
                        AccionPaso.Completar, Pantalla: OrdenCompraCreate),
                    new(Ancla("compras-guardar"), "Guardar",
                        "Cuando esté todo, tocá «Guardar orden». El recorrido termina acá: guardás vos.", Pantalla: OrdenCompraCreate)
                ],
                PermisosTarea: [ComprasCrear]),
            new("recibir-mercaderia", "Recibir la mercadería de una orden", Introduccion, OrdenCompraIndex, [ComprasVer],
                ["Views/OrdenCompra/Index_tw.cshtml", "Views/OrdenCompra/_OrdenCompraFila.cshtml", "Views/OrdenCompra/Details_tw.cshtml"],
                [
                    new(Ancla("compras-buscar"), "Buscá la orden",
                        "Si hay muchas, buscá la orden por número o por proveedor.", AccionPaso.Completar),
                    new(Ancla("compras-recibir"), "Recibir mercadería",
                        "Tocá «Recibir mercadería» en la orden que llegó. Lo tienen las órdenes enviadas, confirmadas o en tránsito.", AccionPaso.Tocar),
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
                ],
                PermisosTarea: [ComprasRecibir],
                Requisito: new("una orden de compra Enviada, Confirmada o En tránsito", "compras-avanzar-estado")),
            // S-06: la factura de una orden que ya llegó, desde el filtro «Para facturar» del listado. Termina en el botón: el comprobante lo
            // explica el recorrido de Cuentas por pagar.
            new("compras-cargar-factura", "Cargar la factura de una orden recibida", Introduccion, OrdenCompraIndex, [ComprasVer],
                [VistaOrdenes, VistaOrdenesResultados, VistaOrdenFila],
                [
                    new(Ancla("compras-para-facturar"), "Para facturar",
                        "Tocá «Para facturar»: son las órdenes que ya llegaron y todavía no tienen factura.", AccionPaso.Tocar, Navega: true),
                    new(Ancla("compras-cargar-factura-fila"), "Cargar factura",
                        "Tocá «Cargar factura» en la orden: se abre el comprobante con el proveedor y la orden ya elegidos. También está en la ficha de la orden, como «Cargar la factura». El recorrido termina acá.")
                ],
                PermisosTarea: [CuentasVer, CuentasComprobantes],
                Requisito: new("una orden de compra recibida sin factura", "recibir-mercaderia")),
            new("proveedores-registrar-pago", "Registrar un pago a un proveedor", Introduccion, CuentasIndex, [CuentasVer],
                [VistaCuentas, VistaCuentasResultados, "Views/CuentaPorPagar/Pagar_tw.cshtml", VistaPagoEncabezado, VistaPagoComoPagas],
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
                    new(Ancla("proveedores-pago-origen"), "Cuenta de donde sale",
                        "En «Cuenta de donde sale», elegí la cuenta de pago de la que sale la plata. Si hay una sola, ya viene elegida; si falta la tuya, tocá «Crear otra cuenta». No descuenta nada de la caja de ventas.",
                        AccionPaso.Completar, Pantalla: CuentasPagarPantalla),
                    new(Ancla("proveedores-pago-fecha"), "Fecha y referencia",
                        "Revisá la «Fecha del pago». En «Referencia (opcional)» podés anotar el número de transferencia, de recibo o de cheque.",
                        AccionPaso.Completar, Pantalla: CuentasPagarPantalla),
                    new(Ancla("proveedores-pago-registrar"), "Registrar",
                        "«Total del pago» es la suma de lo que le pagás a cada factura. Cuando esté todo, tocá «Registrar pago». El recorrido termina acá: registrás vos.",
                        Pantalla: CuentasPagarPantalla)
                ],
                PermisosTarea: [CuentasPagar],
                Requisito: new("una factura de proveedor con saldo y una cuenta de pago activa", "proveedores-registrar-comprobante")),

            // Proveedores, armado como el listado de Clientes (S-15, tanda 6): la fila tiene «Ver» y, en «Más», Nueva orden, Registrar pago,
            // Editar datos, Desactivar (o Reactivar) y, si no tiene historia, Eliminar; activos o inactivos se eligen en «Más filtros»
            // (proveedores-estados es ese botón).
            new("proveedores-buscar", "Buscar un proveedor y ver su ficha", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas, VistaProveedorFicha],
                [
                    BuscarProveedor,
                    new(Ancla("proveedores-estados"), "Activos e inactivos",
                        "Al entrar ves los proveedores activos. Para ver los que dejaste de usar, abrí «Más filtros» y elegí «Inactivos» en «Mostrar»."),
                    VerProveedor,
                    new(Ancla("proveedores-ficha-resumen"), "La ficha",
                        "Arriba, lo que le debés, lo vencido y sus órdenes abiertas. Debajo, lo que tenés pendiente con él, cada cosa con su acción, y lo que le comprás. El recorrido termina acá.",
                        Pantalla: ProveedorDetails)
                ],
                Requisito: new("al menos un proveedor", "proveedores-cargar")),
            new("proveedores-editar", "Cambiar los datos de un proveedor", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas, "Views/Proveedor/_ProveedorModales.cshtml", "Views/Proveedor/_ProveedorFormFields.cshtml"],
                [
                    BuscarProveedor,
                    MasDeLaFila,
                    EditarDesdeLaFila,
                    new(Ancla("proveedores-datos"), "Los datos",
                        "Cambiá lo que haga falta. La «Razón social» y el «CUIT» siguen siendo obligatorios.", AccionPaso.Completar),
                    GuardarProveedor
                ],
                PermisosTarea: [ProveedoresEditar],
                Requisito: new("al menos un proveedor", "proveedores-cargar")),
            // P-30: «Desactivar» y «Reactivar» cambian solo el estado (ProveedorController.CambiarActividad). Están en el «Más» de la fila
            // (tanda 6) y en la ficha; el recorrido usa la fila, que no necesita abrir la ficha. La casilla «Proveedor activo» de Editar sigue.
            new("proveedores-desactivar", "Desactivar un proveedor", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas],
                [
                    BuscarProveedor,
                    MasDeLaFila,
                    new(Ancla("proveedores-fila-desactivar"), "Desactivar",
                        "Tocá «Desactivar» y confirmá con «Sí, desactivar». Deja de ofrecerse para órdenes de compra nuevas; las que ya tiene siguen y su historia queda. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ProveedoresEditar],
                Requisito: new("un proveedor activo", "proveedores-cargar")),
            new("proveedores-reactivar", "Reactivar un proveedor", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas],
                [
                    new(Ancla("proveedores-estados"), "Más filtros", "Tocá «Más filtros».", AccionPaso.Tocar),
                    new("#proveedores-filtros", "Los inactivos",
                        "En «Mostrar» elegí «Inactivos» y tocá «Aplicar filtros»: la lista muestra los proveedores que dejaste de usar. Después tocá «Siguiente».",
                        AccionPaso.Completar),
                    MasDeLaFila,
                    new(Ancla("proveedores-fila-reactivar"), "Reactivar",
                        "Tocá «Reactivar»: vuelve a ofrecerse para órdenes de compra. No pide confirmación. El recorrido termina acá: lo tocás vos.")
                ],
                PermisosTarea: [ProveedoresEditar],
                Requisito: new("un proveedor inactivo", "proveedores-desactivar")),
            new("proveedores-eliminar", "Eliminar un proveedor", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas],
                [
                    BuscarProveedor,
                    MasDeLaFila,
                    new(Ancla("proveedores-eliminar"), "Eliminar",
                        "Tocá «Eliminar» y confirmá. Aparece solo si no tiene órdenes de compra, cheques vigentes, saldo en la cuenta corriente ni reclamos al proveedor sin resolver; si los tiene, no aparece y lo podés desactivar. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ProveedoresEliminar],
                Requisito: new("un proveedor sin órdenes de compra, cheques vigentes, saldos ni reclamos sin resolver", "proveedores-cargar")),

            new("proveedores-anular-cheques", "Anular los cheques del sistema anterior", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas, "Views/Proveedor/Details_tw.cshtml"],
                [
                    BuscarProveedor,
                    VerProveedor,
                    new("#motivo-cheques", "Escribí el motivo",
                        "En «Cheques del sistema anterior», escribí por qué los anulás. Queda guardado en cada cheque.",
                        AccionPaso.Completar, Pantalla: ProveedorDetails),
                    new(Ancla("proveedores-cheques-anular"), "Anular los cheques",
                        "Tocá «Anular los cheques» y confirmá con «Sí, anular los cheques». No se deshace, y los que respaldan un pago vigente quedan. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: ProveedorDetails)
                ],
                PermisosTarea: [ChequesVer, ChequesAnular],
                // Sin recorrido que lo cree: los cheques del sistema anterior ya no se cargan en ninguna pantalla.
                Requisito: new("un proveedor con cheques del sistema anterior sin cobrar ni anular")),

            // Órdenes de compra: el número abre la ficha; el cambio de estado está en la fila y lo demás en «Más».
            new("compras-seguir", "Buscar una orden y ver su estado", Introduccion, OrdenCompraIndex, [ComprasVer],
                [VistaOrdenes, VistaOrdenesResultados, VistaOrdenFila, "Views/OrdenCompra/Details_tw.cshtml", "Views/OrdenCompra/_OcFichaRecorrido.cshtml"],
                [
                    new(Ancla("compras-buscar"), "Buscá la orden", "Escribí el número de la orden o el nombre del proveedor.", AccionPaso.Completar),
                    new(Ancla("compras-esperando"), "Por estado",
                        "Tocá «Esperando mercadería»: son las enviadas, confirmadas o en tránsito. «Por enviar» son los borradores.",
                        AccionPaso.Tocar, Navega: true),
                    new(Ancla("compras-numero"), "Abrí la orden", "Tocá el número de la orden.", AccionPaso.Tocar),
                    new(Ancla("compras-estado"), "Su estado",
                        "Al lado del número está el estado y, si ya pasó la fecha, «Entrega vencida».",
                        Pantalla: OrdenCompraDetails),
                    new(Ancla("compras-recorrido"), "El recorrido",
                        "Los cuatro pasos de la compra: Pedida, Mercadería, Factura y Pago. Cada uno dice si está hecho, si es el de ahora o si falta. El recorrido termina acá.",
                        Pantalla: OrdenCompraDetails)
                ],
                Requisito: new("una orden de compra Enviada, Confirmada o En tránsito", "orden-de-compra")),
            new("compras-avanzar-estado", "Mandar una orden al proveedor", Introduccion, OrdenCompraIndex, [ComprasVer],
                [VistaOrdenes, VistaOrdenesResultados, VistaOrdenFila],
                [
                    new(Ancla("compras-por-enviar"), "Por enviar", "Tocá «Por enviar»: son las órdenes en borrador.", AccionPaso.Tocar, Navega: true),
                    new(Ancla("compras-avanzar"), "El paso siguiente",
                        "Tocá «Mandar al proveedor» en la fila cuando se la mandaste. Te pide confirmar. Si después el proveedor te avisa, «Marcar como confirmada» y «Marcar en tránsito» están en «Más». El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ComprasEditar],
                Requisito: new("una orden de compra en Borrador", "orden-de-compra")),
            new("compras-editar", "Editar una orden de compra", Introduccion, OrdenCompraIndex, [ComprasVer],
                [VistaOrdenes, VistaOrdenesResultados, VistaOrdenFila, "Views/OrdenCompra/Create_tw.cshtml"],
                [
                    new(Ancla("compras-por-enviar"), "Por enviar",
                        "Tocá «Por enviar». Se pueden editar las órdenes en borrador o enviadas.", AccionPaso.Tocar, Navega: true),
                    new(Ancla("compras-mas"), "Más", "Tocá «Más» en la fila de la orden.", AccionPaso.Tocar),
                    new(Ancla("compras-editar"), "Editar", "Tocá «Editar».", AccionPaso.Tocar),
                    new(Ancla("compras-agregar"), "Productos",
                        "Agregá productos como al hacerla, o cambiá la cantidad y el precio de los que ya están.", AccionPaso.Completar,
                        Pantalla: OrdenCompraEdit),
                    new(Ancla("compras-guardar"), "Guardar", "Tocá «Guardar cambios». El recorrido termina acá: guardás vos.",
                        Pantalla: OrdenCompraEdit)
                ],
                PermisosTarea: [ComprasEditar],
                Requisito: new("una orden de compra en Borrador", "orden-de-compra")),
            new("compras-cancelar", "Cancelar una orden de compra", Introduccion, OrdenCompraIndex, [ComprasVer],
                [VistaOrdenes, VistaOrdenFila],
                [
                    new(Ancla("compras-buscar"), "Buscá la orden", "Escribí el número de la orden o el nombre del proveedor.", AccionPaso.Completar),
                    new(Ancla("compras-mas"), "Más", "Tocá «Más» en la fila de la orden.", AccionPaso.Tocar),
                    new(Ancla("compras-cancelar"), "Cancelar la orden",
                        "Tocá «Cancelar la orden» y confirmá. La orden queda cancelada, como constancia, y no se deshace; lo que ya llegó queda en el stock. En la ficha de la orden, el botón está a la vista. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [ComprasCancelar],
                Requisito: new("una orden de compra que todavía no se recibió ni se canceló", "orden-de-compra")),
            new("compras-eliminar", "Eliminar una orden en borrador", Introduccion, OrdenCompraIndex, [ComprasVer],
                [VistaOrdenes, VistaOrdenesResultados, VistaOrdenFila, "Views/OrdenCompra/Delete_tw.cshtml"],
                [
                    new(Ancla("compras-por-enviar"), "Por enviar",
                        "Tocá «Por enviar»: solo una orden en borrador se elimina. Las demás se cancelan.", AccionPaso.Tocar, Navega: true),
                    new(Ancla("compras-mas"), "Más", "Tocá «Más» en la fila de la orden.", AccionPaso.Tocar),
                    new(Ancla("compras-eliminar"), "Eliminar", "Tocá «Eliminar». Se abre una página que muestra lo que se borra.", AccionPaso.Tocar),
                    new("#oc-eliminar-resumen", "Qué se elimina", "Revisá el proveedor, el total y los productos de la orden.",
                        Pantalla: OrdenCompraDelete),
                    new(Ancla("compras-eliminar-acciones"), "Eliminar",
                        "Tocá «Eliminar la orden». La orden desaparece de los listados y no se deshace. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: OrdenCompraDelete)
                ],
                PermisosTarea: [ComprasCancelar],
                Requisito: new("una orden de compra en Borrador", "orden-de-compra")),

            // Cuentas por pagar. Comprobante y anticipo empiezan en la ficha del proveedor («Cargar factura o nota» y «Adelantar dinero» en su
            // «Más»), que los abre con el proveedor ya elegido. Desde la tanda 5 el comprobante no tiene el paso «¿De qué proveedor?»: sin
            // proveedor, el formulario lo pide en su buscador.
            new("proveedores-registrar-comprobante", "Registrar una factura del proveedor", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas, VistaProveedorContexto, "Views/CuentaPorPagar/Crear_tw.cshtml"],
                [
                    BuscarProveedor,
                    VerProveedor,
                    MasDelProveedor,
                    new("#proveedor-contexto-mas", "Cargar factura o nota", "Tocá «Cargar factura o nota».", AccionPaso.Tocar, Pantalla: ProveedorDetails),
                    new(Ancla("proveedores-comprobante-datos"), "El comprobante",
                        "Elegí el «Tipo» y escribí el «Número de comprobante» como figura en el papel y la «Fecha de emisión». Si tiene vencimiento, «Contado», «A 30 días» o «A 60 días» lo ponen desde esa fecha.",
                        AccionPaso.Completar, Pantalla: CuentasCrear),
                    new(Ancla("proveedores-comprobante-importes"), "Importes",
                        "Escribí el «Neto» y el «IVA»; sin IVA, escribí 0.", AccionPaso.Completar, Pantalla: CuentasCrear),
                    new(Ancla("proveedores-comprobante-registrar"), "Registrar",
                        "El «Total del comprobante» se calcula solo. Tocá «Registrar comprobante». No mueve Caja, stock ni costos. El recorrido termina acá: registrás vos.",
                        Pantalla: CuentasCrear)
                ],
                PermisosTarea: [CuentasVer, CuentasComprobantes],
                Requisito: new("al menos un proveedor", "proveedores-cargar")),
            new("proveedores-registrar-anticipo", "Adelantarle dinero a un proveedor", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas, VistaProveedorContexto, "Views/CuentaPorPagar/Anticipar_tw.cshtml", VistaPagoEncabezado,
                 VistaPagoComoPagas],
                [
                    BuscarProveedor,
                    VerProveedor,
                    MasDelProveedor,
                    new("#proveedor-contexto-mas", "Adelantar dinero", "Tocá «Adelantar dinero».", AccionPaso.Tocar, Pantalla: ProveedorDetails),
                    new(Ancla("proveedores-anticipo-cuanto"), "Cuánto le adelantás",
                        "Escribí el «Importe del adelanto».", AccionPaso.Completar, Pantalla: CuentasAnticipar),
                    new(Ancla("proveedores-anticipo-como"), "Cómo pagás",
                        "Elegí el medio y la cuenta de pago de la que sale el dinero, y revisá la «Fecha del adelanto».", AccionPaso.Completar,
                        Pantalla: CuentasAnticipar),
                    new(Ancla("proveedores-anticipo-registrar"), "Registrar",
                        "Tocá «Registrar adelanto». Queda como saldo a favor, para usarlo después en sus facturas. El recorrido termina acá: registrás vos.",
                        Pantalla: CuentasAnticipar)
                ],
                PermisosTarea: [CuentasVer, CuentasPagar],
                Requisito: new("un proveedor y una cuenta de pago activa", "proveedores-cargar")),
            // Tanda 7: el adelanto con saldo está siempre en «A favor sin usar» de la cuenta corriente, elija el período que elija.
            new("proveedores-aplicar-anticipo", "Usar un adelanto en facturas", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas, VistaProveedorFicha, VistaProveedorContexto, VistaEstadoCuenta,
                 "Views/CuentaPorPagar/AplicarAnticipo_tw.cshtml", VistaUsarSaldo, VistaImputacion],
                [
                    BuscarProveedor,
                    VerProveedor,
                    VerCuentaCorriente,
                    new(Ancla("proveedores-ec-usar-adelanto"), "Usar en facturas",
                        "En «A favor sin usar», tocá «Usar en facturas» en el adelanto. Aparece si el proveedor tiene alguna factura con saldo.",
                        AccionPaso.Tocar, Pantalla: CuentasEstadoCuenta),
                    new(Ancla("proveedores-imputar-facturas"), "En qué facturas",
                        "Ya viene repartido de la factura más vieja a la más nueva. Cambialo si querés: «Completar» pone el saldo de la factura sin pasar lo que queda.",
                        AccionPaso.Completar, Pantalla: CuentasAplicarAnticipo),
                    new(Ancla("proveedores-usar-confirmar"), "Usar",
                        "«Usás» suma lo que elegiste. Tocá «Usar», que dice el importe. El recorrido termina acá: lo usás vos.",
                        Pantalla: CuentasAplicarAnticipo)
                ],
                PermisosTarea: [CuentasVer, CuentasPagar],
                Requisito: new("un adelanto con saldo sin usar y una factura del mismo proveedor con saldo", "proveedores-registrar-anticipo")),
            new("proveedores-aplicar-nota-credito", "Usar una nota de crédito en facturas", Introduccion, CuentasIndex, [CuentasVer],
                [VistaCuentas, VistaCuentasResultados, "Views/CuentaPorPagar/Detalle_tw.cshtml", "Views/CuentaPorPagar/ImputarNotaCredito_tw.cshtml",
                 VistaUsarSaldo, VistaImputacion],
                [
                    new(Ancla("proveedores-cuentas-buscar"), "Buscá la nota de crédito",
                        "Si son muchos comprobantes, buscala por su número.", AccionPaso.Completar),
                    new(Ancla("proveedores-cuentas-nc"), "Abrí la nota de crédito", "Tocá el número de la nota de crédito.", AccionPaso.Tocar),
                    new(Ancla("proveedores-nc-aplicar"), "Usar en facturas",
                        "Tocá «Usar en facturas». Aparece si a la nota de crédito le queda saldo.", AccionPaso.Tocar, Pantalla: CuentasDetalle),
                    new(Ancla("proveedores-imputar-facturas"), "En qué facturas",
                        "Ya viene repartida de la factura más vieja a la más nueva del mismo proveedor. Cambiala si querés: «Completar» pone lo que se puede.",
                        AccionPaso.Completar, Pantalla: CuentasImputarNotaCredito),
                    new(Ancla("proveedores-usar-confirmar"), "Usar",
                        "«Usás» suma lo que elegiste. Tocá «Usar», que dice el importe. El recorrido termina acá: la usás vos.",
                        Pantalla: CuentasImputarNotaCredito)
                ],
                PermisosTarea: [CuentasPagar],
                Requisito: new("una nota de crédito de proveedor con saldo y una factura del mismo proveedor", "proveedores-registrar-comprobante")),

            // Anular: el comprobante desde el listado; el pago y el adelanto desde «Movimientos» de la cuenta corriente del proveedor.
            new("proveedores-anular-comprobante", "Anular un comprobante", Introduccion, CuentasIndex, [CuentasVer],
                [VistaCuentas, VistaCuentasResultados, "Views/CuentaPorPagar/Detalle_tw.cshtml", VistaAnular],
                [
                    new(Ancla("proveedores-cuentas-buscar"), "Buscá el comprobante", "Si son muchos, buscalo por su número.", AccionPaso.Completar),
                    new(Ancla("proveedores-cuentas-numero"), "Abrí el comprobante", "Tocá el número del comprobante.", AccionPaso.Tocar),
                    new(Ancla("proveedores-comprobante-anular"), "Anular",
                        "Abajo, tocá «Anular comprobante». Si tiene pagos o aplicaciones vigentes, primero hay que anular esos.", AccionPaso.Tocar,
                        Pantalla: CuentasDetalle),
                    MotivoAnulacion with { Pantalla = CuentasDetalle },
                    ConfirmarAnulacion with { Pantalla = CuentasDetalle }
                ],
                PermisosTarea: [CuentasAnular],
                Requisito: new("una factura de proveedor vigente, sin pagos aplicados", "proveedores-registrar-comprobante")),
            new("proveedores-anular-pago", "Anular un pago a un proveedor", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas, VistaProveedorFicha, VistaProveedorContexto, VistaEstadoCuenta, "Views/CuentaPorPagar/Pago_tw.cshtml", VistaAnular],
                [
                    BuscarProveedor,
                    VerProveedor,
                    VerCuentaCorriente,
                    new(Ancla("proveedores-ec-pago"), "El pago",
                        "En «Movimientos», tocá el pago que vas a anular. Si es de hace más de 3 meses, tocá antes «Todo»; si no está en la página, tocá «Anterior».", AccionPaso.Tocar,
                        Pantalla: CuentasEstadoCuenta),
                    new(Ancla("proveedores-pago-anular"), "Anular", "Abajo, tocá «Anular pago». Las facturas vuelven a tener ese saldo.",
                        AccionPaso.Tocar, Pantalla: CuentasPago),
                    MotivoAnulacion with { Pantalla = CuentasPago },
                    ConfirmarAnulacion with { Pantalla = CuentasPago }
                ],
                PermisosTarea: [CuentasVer, CuentasAnular],
                Requisito: new("un pago registrado a un proveedor", "proveedores-registrar-pago")),
            new("proveedores-anular-anticipo", "Anular un adelanto", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas, VistaProveedorFicha, VistaProveedorContexto, VistaEstadoCuenta, "Views/CuentaPorPagar/Anticipo_tw.cshtml", VistaAnular],
                [
                    BuscarProveedor,
                    VerProveedor,
                    VerCuentaCorriente,
                    new(Ancla("proveedores-ec-anticipo"), "El adelanto",
                        "En «Movimientos», tocá el adelanto que vas a anular. Si es de hace más de 3 meses, tocá antes «Todo»; si no está en la página, tocá «Anterior».", AccionPaso.Tocar,
                        Pantalla: CuentasEstadoCuenta),
                    new(Ancla("proveedores-anticipo-anular"), "Anular",
                        "Abajo, tocá «Anular adelanto». Si está usado en facturas, primero anulá esas aplicaciones.", AccionPaso.Tocar,
                        Pantalla: CuentasAnticipo),
                    MotivoAnulacion with { Pantalla = CuentasAnticipo },
                    ConfirmarAnulacion with { Pantalla = CuentasAnticipo }
                ],
                PermisosTarea: [CuentasVer, CuentasAnular],
                Requisito: new("un adelanto vigente a un proveedor, sin usar en facturas", "proveedores-registrar-anticipo")),
            new("proveedores-anular-aplicacion", "Anular la aplicación de un adelanto", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas, VistaProveedorFicha, VistaProveedorContexto, VistaEstadoCuenta, "Views/CuentaPorPagar/Anticipo_tw.cshtml", VistaAnular],
                [
                    BuscarProveedor,
                    VerProveedor,
                    VerCuentaCorriente,
                    new(Ancla("proveedores-ec-anticipo"), "El adelanto",
                        "En «Movimientos», tocá el adelanto. Si es de hace más de 3 meses, tocá antes «Todo»; si no está en la página, tocá «Anterior».", AccionPaso.Tocar,
                        Pantalla: CuentasEstadoCuenta),
                    new(Ancla("proveedores-aplicacion-anular"), "La aplicación",
                        "En «Facturas a las que se aplicó», tocá «Anular aplicación» en la factura. Su saldo vuelve al adelanto.", AccionPaso.Tocar,
                        Pantalla: CuentasAnticipo),
                    MotivoAnulacion with { Pantalla = CuentasAnticipo },
                    ConfirmarAnulacion with { Pantalla = CuentasAnticipo }
                ],
                PermisosTarea: [CuentasVer, CuentasAnular],
                Requisito: new("un adelanto usado en una factura", "proveedores-aplicar-anticipo")),
            new("proveedores-anular-aplicacion-nc", "Anular la aplicación de una nota de crédito", Introduccion, CuentasIndex, [CuentasVer],
                [VistaCuentas, VistaCuentasResultados, "Views/CuentaPorPagar/Detalle_tw.cshtml", VistaAnular],
                [
                    new(Ancla("proveedores-cuentas-buscar"), "Buscá la nota de crédito",
                        "Si son muchos comprobantes, buscala por su número.", AccionPaso.Completar),
                    new(Ancla("proveedores-cuentas-nc"), "Abrí la nota de crédito", "Tocá el número de la nota de crédito.", AccionPaso.Tocar),
                    new(Ancla("proveedores-aplicacion-anular"), "La aplicación",
                        "En las facturas a las que se aplicó, tocá «Anular aplicación». La nota de crédito recupera ese saldo.", AccionPaso.Tocar,
                        Pantalla: CuentasDetalle),
                    MotivoAnulacion with { Pantalla = CuentasDetalle },
                    ConfirmarAnulacion with { Pantalla = CuentasDetalle }
                ],
                PermisosTarea: [CuentasAnular],
                Requisito: new("una nota de crédito aplicada a una factura", "proveedores-aplicar-nota-credito")),

            // Lo que le debés: el listado, la cuenta corriente y la antigüedad.
            new("proveedores-deuda", "Ver lo que le debés a los proveedores", Introduccion, CuentasIndex, [CuentasVer], [VistaCuentas, VistaCuentasResultados],
                [
                    new("[data-cxp-resumen-listado]", "Les debés",
                        "Arriba, «Les debés»: lo que les debés a todos los proveedores, menos lo que tenés a favor. Al lado, lo «Vencido» y lo que «Vence en 7 días». La búsqueda cambia la lista, no esas cifras."),
                    new(Ancla("proveedores-cuentas-buscar"), "Buscar",
                        "Escribí el número del comprobante o el nombre del proveedor, por su razón social o su nombre de fantasía: la lista cambia mientras escribís."),
                    new(Ancla("proveedores-cuentas-vencidos"), "Vencidas",
                        "«Por pagar» y «Vencidas» dicen cuántos comprobantes hay. Tocá «Vencidas» para ver solo lo que ya venció, primero lo que venció antes. «Todas» vuelve a la lista entera.",
                        AccionPaso.Tocar, Navega: true),
                    // «Más filtros» se explica sin abrirlo: el panel es un popover (capa superior) y, en un celular, el globo del recorrido
                    // quedaba debajo de él (Driver.js solo sube el globo a la capa superior dentro de un <dialog>). Como en Clientes.
                    new(Ancla("proveedores-cuentas-mas-filtros"), "Más filtros",
                        "En «Más filtros» elegís el «Proveedor», el «Tipo», el «Estado» o las fechas de vencimiento, o marcás «Notas de crédito sin usar». «Aplicar filtros» muestra la lista. El recorrido termina acá.")
                ]),
            new("proveedores-cuenta-corriente", "Ver la cuenta corriente de un proveedor", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas, VistaProveedorFicha, VistaProveedorContexto, VistaEstadoCuenta],
                [
                    BuscarProveedor,
                    VerProveedor,
                    VerCuentaCorriente,
                    new(Ancla("proveedores-ec-saldos"), "Saldos", "Arriba, «Le debés»: las «Facturas sin pagar» menos lo que tenés a favor, que ya está restado.",
                        Pantalla: CuentasEstadoCuenta),
                    new(Ancla("proveedores-ec-periodo"), "El período",
                        "Al entrar ves los «Últimos 3 meses». Para otro período tocá «Este año» o «Todo», o escribí «Desde» y «Hasta» y tocá «Ver».",
                        Pantalla: CuentasEstadoCuenta),
                    new(Ancla("proveedores-ec-movimientos"), "Movimientos",
                        "Cada factura, pago, adelanto y nota de crédito del período, con el saldo después de cada uno. La primera fila es el saldo anterior. Tocá uno para ver su detalle. El recorrido termina acá.",
                        Pantalla: CuentasEstadoCuenta)
                ],
                PermisosTarea: [CuentasVer],
                Requisito: new("al menos un proveedor", "proveedores-cargar")),
            new("proveedores-imprimir-estado-cuenta", "Imprimir el estado de cuenta de un proveedor", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas, VistaProveedorFicha, VistaProveedorContexto, VistaEstadoCuenta],
                [
                    BuscarProveedor,
                    VerProveedor,
                    VerCuentaCorriente,
                    new(Ancla("proveedores-ec-periodo"), "El período",
                        "Elegí qué imprimir: «Últimos 3 meses», «Este año» o «Todo», o escribí «Desde» y «Hasta» y tocá «Ver».", AccionPaso.Completar,
                        Pantalla: CuentasEstadoCuenta),
                    new(Ancla("proveedores-ec-imprimir"), "Imprimir",
                        "Tocá «Imprimir estado de cuenta»: sale el proveedor con su CUIT y su dirección, el período, el saldo anterior, los movimientos y el saldo final. Si el período tiene varias páginas se imprime la que ves; para imprimirlo entero, tocá antes «Ver todo el período en una página». El recorrido termina acá: imprimís vos.",
                        Pantalla: CuentasEstadoCuenta)
                ],
                PermisosTarea: [CuentasVer],
                Requisito: new("un proveedor con movimientos en su cuenta corriente", "proveedores-registrar-comprobante")),
            new("proveedores-imprimir-orden-pago", "Imprimir la orden de pago", Introduccion, ProveedorIndex, [ProveedoresVer],
                [VistaProveedores, VistaProveedoresFilas, VistaProveedorFicha, VistaProveedorContexto, VistaEstadoCuenta, "Views/CuentaPorPagar/Pago_tw.cshtml"],
                [
                    BuscarProveedor,
                    VerProveedor,
                    VerCuentaCorriente,
                    new(Ancla("proveedores-ec-pago"), "El pago",
                        "En «Movimientos», tocá el pago. Si es de hace más de 3 meses, tocá antes «Todo»; si no está en la página, tocá «Anterior».", AccionPaso.Tocar,
                        Pantalla: CuentasEstadoCuenta),
                    new(Ancla("proveedores-pago-imprimir"), "Imprimir",
                        "Tocá «Imprimir orden de pago»: sale el número, la fecha, el proveedor con su CUIT y su dirección, el importe, el medio, la cuenta, la referencia y los comprobantes que paga, con lugar para las firmas. El recorrido termina acá: imprimís vos.",
                        Pantalla: CuentasPago)
                ],
                PermisosTarea: [CuentasVer],
                Requisito: new("un pago registrado a un proveedor", "proveedores-registrar-pago")),
            new("proveedores-antiguedad", "Ver la antigüedad de la deuda", Introduccion, CuentasIndex, [CuentasVer],
                [VistaCuentas, "Views/Shared/_ModuloSubTabsNav.cshtml", "Views/CuentaPorPagar/Antiguedad_tw.cshtml"],
                [
                    // Tanda 7: «Por proveedor» es una vista de «Facturas y pagos» (sub-pestaña), ya no un botón del listado.
                    new(Ancla("modulo-vistas"), "Por proveedor", "Tocá «Por proveedor».", AccionPaso.Tocar),
                    new(Ancla("proveedores-antiguedad-filtro"), "Un proveedor",
                        "Para ver uno solo, elegí el «Proveedor» y tocá «Ver».", AccionPaso.Completar, Pantalla: CuentasAntiguedad),
                    new(Ancla("proveedores-antiguedad-tabla"), "Por antigüedad",
                        "Las facturas sin pagar de cada proveedor, separadas en «Por vencer», «Vencido 1 a 30 días», «Vencido 31 a 60 días» y «Vencido más de 60 días». Al final, lo que está «A favor sin usar» (notas de crédito y adelantos), que no se descuenta de los tramos. Tocá un proveedor para ver su cuenta corriente. El recorrido termina acá.",
                        Pantalla: CuentasAntiguedad)
                ]),

            // «Pagos hechos» (Tesoreria/Index, tanda 7): lo ve quien ve Tesorería; las cuentas de pago se cargan con tesoreria.configure, en
            // la ventana «Cuentas de pago» de «Más». Las claves tesoreria-* y «origen» de los recorridos quedan como estaban: las citan la
            // ayuda de cada pantalla y la documentación del manual.
            new("tesoreria-consultar", "Ver lo que salió de cada cuenta", Introduccion, TesoreriaIndex, [TesoreriaVer], [VistaTesoreria, VistaPagosHechos],
                [
                    // Primero el período: al entrar es «Este mes», que a principio de mes suele estar vacío; el mes pasado muestra el resto.
                    new(Ancla("tesoreria-mes-pasado"), "El período", "Al entrar ves «Este mes». Tocá «Mes pasado» para ver el anterior.",
                        AccionPaso.Tocar, Navega: true),
                    new(Ancla("tesoreria-egresos"), "Cuánto salió",
                        "Lo que se pagó y se adelantó a proveedores en el período, sin lo anulado. No incluye la caja de ventas.", Opcional: true),
                    new(Ancla("tesoreria-por-cuenta"), "De cada cuenta",
                        "Debajo, lo que salió de cada cuenta de pago. Tocá una para ver solo sus pagos y adelantos; «Todas las cuentas» vuelve a mostrar todo.",
                        Opcional: true),
                    new(Ancla("tesoreria-lista"), "Los pagos y adelantos",
                        "Cada pago y cada adelanto del período, con su número, el proveedor, la cuenta y el importe. Uno anulado se ve marcado y no suma.",
                        Opcional: true),
                    new(Ancla("tesoreria-otro-periodo"), "Otro período",
                        "Para otras fechas, escribí «Desde» y «Hasta» y tocá «Ver». El recorrido termina acá.", AccionPaso.Completar)
                ]),
            new("tesoreria-nuevo-origen", "Crear una cuenta de pago", Introduccion, TesoreriaIndex, [TesoreriaVer], [VistaTesoreria, VistaCuenta],
                [
                    MasDePagosHechos,
                    AbrirCuentas,
                    new(Ancla("tesoreria-nuevo"), "Nueva cuenta", "Tocá «Nueva cuenta». Se abre una ventana para sus datos.", AccionPaso.Tocar),
                    new(Ancla("tesoreria-datos"), "Los datos",
                        "Escribí el «Nombre» como aparece al registrar un pago y elegí el «Tipo». El «Código» se completa solo con el nombre y lo podés cambiar.",
                        AccionPaso.Completar),
                    new(Ancla("tesoreria-guardar"), "Guardar",
                        "Tocá «Guardar». La cuenta queda disponible para pagos y adelantos. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [TesoreriaConfigurar]),
            new("tesoreria-editar-origen", "Cambiar una cuenta de pago", Introduccion, TesoreriaIndex, [TesoreriaVer], [VistaTesoreria, VistaCuenta],
                [
                    MasDePagosHechos,
                    AbrirCuentas,
                    BuscarCuenta,
                    EditarCuenta,
                    new(Ancla("tesoreria-datos"), "Los datos",
                        "Cambiá el «Nombre», el «Tipo» o el «Código». Los pagos ya hechos con esta cuenta también se ven con el nombre nuevo.",
                        AccionPaso.Completar),
                    GuardarCuenta
                ],
                PermisosTarea: [TesoreriaConfigurar],
                Requisito: new("al menos una cuenta de pago", "tesoreria-nuevo-origen")),
            new("tesoreria-desactivar-origen", "Desactivar una cuenta de pago", Introduccion, TesoreriaIndex, [TesoreriaVer],
                [VistaTesoreria, VistaCuenta],
                [
                    MasDePagosHechos,
                    AbrirCuentas,
                    BuscarCuenta,
                    EditarCuenta,
                    new(Ancla("tesoreria-activo"), "Activa",
                        "Desmarcá «Activa»: deja de ofrecerse para nuevos pagos y adelantos, y lo que ya se pagó con ella queda.", AccionPaso.Completar),
                    GuardarCuenta
                ],
                PermisosTarea: [TesoreriaConfigurar],
                Requisito: new("al menos una cuenta de pago activa", "tesoreria-nuevo-origen")),
            new("tesoreria-eliminar-origen", "Eliminar una cuenta de pago", Introduccion, TesoreriaIndex, [TesoreriaVer], [VistaTesoreria],
                [
                    MasDePagosHechos,
                    AbrirCuentas,
                    BuscarCuenta,
                    new(Ancla("tesoreria-eliminar"), "Eliminar",
                        "Tocá «Eliminar» en la fila y confirmá. Solo lo tienen las cuentas sin movimientos: una con movimientos se desactiva. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [TesoreriaConfigurar],
                Requisito: new("una cuenta de pago sin movimientos", "tesoreria-nuevo-origen"))
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("cargar-un-proveedor", Clave, "Cargar y consultar un proveedor",
                "Qué datos pide, qué muestra su ficha (lo que le debés, sus órdenes y sus productos) y cómo dejar de usarlo.",
                ["proveedor", "proveedores", "alta", "nuevo", "cuit", "razon social", "ficha", "le debes", "deuda", "inactivo", "desactivar", "reactivar", "eliminar", "baja"],
                [ProveedoresVer, ProveedoresCrear, ProveedoresEditar],
                [ProveedorIndex, ProveedorDetails],
                "~/Views/Ayuda/Guias/Proveedores/_CargarUnProveedor.cshtml",
                "proveedores-cargar",
                [new("proveedores/cargar-un-proveedor/listado", "Pantalla Proveedores, con el buscador, el botón para cargar uno nuevo y la lista")],
                ["docs/cierre-final/decisiones-cierre-integral.md (Q-41: D7 y D11)", "Services/ProveedorService.cs", "Controllers/ProveedorController.cs",
                 "Services/ChequeService.cs (AnularHeredadosVigentesAsync, B-6)"],
                OtrosRecorridos: ["proveedores-buscar", "proveedores-editar", "proveedores-desactivar", "proveedores-reactivar", "proveedores-eliminar", "proveedores-anular-cheques"]),
            new("orden-de-compra", Clave, "Hacer una orden de compra y seguirla",
                "Los estados de una orden, cómo se arma, cómo avanza y cuándo se puede editar, cancelar o eliminar.",
                ["orden", "ordenes", "compra", "compras", "pedido", "pedir", "estado", "borrador", "enviada", "confirmada", "transito", "cancelar", "vencida"],
                [ComprasVer, ComprasCrear, ComprasEditar],
                [OrdenCompraIndex, OrdenCompraCreate, OrdenCompraEdit, OrdenCompraDetails, ProveedorDetails],
                "~/Views/Ayuda/Guias/Compras/_OrdenDeCompra.cshtml",
                "orden-de-compra",
                [new("proveedores/orden-de-compra/listado", "Pantalla Órdenes de compra, con el buscador, los filtros y las órdenes con su estado")],
                ["docs/cierre-final/decisiones-cierre-integral.md (Q-41: D2, D3 y D6)", "Helpers/OrdenCompraTransiciones.cs", "Helpers/OrdenCompraUiHelper.cs",
                 "Services/OrdenCompraService.cs", "Views/OrdenCompra/Create_tw.cshtml"],
                OtrosRecorridos: ["compras-seguir", "compras-avanzar-estado", "compras-editar", "compras-cancelar", "compras-eliminar"]),
            new("recibir-mercaderia", Clave, "Recibir la mercadería de una orden",
                "Cómo registrar lo que llegó, qué pasa con el stock y con la orden si llega una parte, y cuándo se registra la factura.",
                ["recibir", "recepcion", "mercaderia", "llego", "stock", "ingreso", "parcial", "completo", "factura"],
                [ComprasRecibir],
                [OrdenCompraIndex, OrdenCompraDetails],
                "~/Views/Ayuda/Guias/Compras/_RecibirMercaderia.cshtml",
                "recibir-mercaderia",
                [],
                ["Services/OrdenCompraService.cs (RecepcionarAsync)", "Views/OrdenCompra/Details_tw.cshtml", "wwwroot/js/ordencompra-details.js"],
                OtrosRecorridos: ["compras-cargar-factura"]),
            new("proveedores-registrar-comprobante", Clave, "Registrar la factura o un comprobante del proveedor",
                "Cargar la factura, la nota de débito o la nota de crédito tal como te la dio el proveedor, para llevar lo que le debés.",
                ["factura", "comprobante", "nota de debito", "nota de credito", "neto", "iva", "vencimiento", "registrar factura", "cargar factura",
                 "cuentas por pagar", "plazo", "30 dias", "repetida", "importes de la orden"],
                [CuentasComprobantes],
                [CuentasCrear, CuentasIndex, OrdenCompraDetails],
                "~/Views/Ayuda/Guias/Proveedores/_RegistrarComprobante.cshtml",
                "proveedores-registrar-comprobante",
                [],
                ["Views/CuentaPorPagar/Crear_tw.cshtml", "Views/CuentaPorPagar/_CxpComprobanteOrden.cshtml", "wwwroot/js/cuenta-por-pagar-comprobante.js",
                 "Controllers/CuentaPorPagarController.cs (Crear)", "Services/CuentaPorPagarService.cs (RegistrarComprobanteAsync)",
                 "Services/CuentaPorPagarService.Comprobante.cs"]),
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
            new("proveedores-anticipos-notas-credito", Clave, "Adelantos y notas de crédito del proveedor",
                "Adelantarle dinero a un proveedor, cargar una nota de crédito y usarlas en sus facturas.",
                ["anticipo", "adelanto", "adelantar", "seña", "nota de credito", "saldo a favor", "aplicar", "imputar", "descuento", "devolucion"],
                [CuentasPagar],
                [CuentasAnticipar, CuentasAnticipo, CuentasAplicarAnticipo, CuentasImputarNotaCredito, CuentasEstadoCuenta],
                "~/Views/Ayuda/Guias/Proveedores/_AnticiposYNotasDeCredito.cshtml",
                "proveedores-registrar-anticipo",
                [],
                ["Views/CuentaPorPagar/Anticipar_tw.cshtml", "Views/CuentaPorPagar/Anticipo_tw.cshtml", "Views/CuentaPorPagar/AplicarAnticipo_tw.cshtml",
                 "Views/CuentaPorPagar/ImputarNotaCredito_tw.cshtml", "Services/CuentaPorPagarService.cs",
                 "TheBuryProyect.Tests/Integration/AyudaModulosEjemplosTests.cs (el ejemplo)"],
                OtrosRecorridos: ["proveedores-aplicar-anticipo", "proveedores-aplicar-nota-credito"]),
            new("proveedores-anular", Clave, "Anular un comprobante, un pago o un adelanto",
                "Corregir un error en Cuentas por pagar: nada se borra, se anula con un motivo y queda en la historia.",
                ["anular", "anulacion", "error", "equivocado", "borrar", "corregir", "motivo", "deshacer pago", "anular factura", "anular adelanto"],
                [CuentasAnular],
                [CuentasDetalle, CuentasPago, CuentasAnticipo],
                "~/Views/Ayuda/Guias/Proveedores/_Anular.cshtml",
                "proveedores-anular-comprobante",
                [],
                ["Views/CuentaPorPagar/_CxpAnular.cshtml", "Views/CuentaPorPagar/Detalle_tw.cshtml", "Views/CuentaPorPagar/Pago_tw.cshtml",
                 "Views/CuentaPorPagar/Anticipo_tw.cshtml", "Services/CuentaPorPagarService.cs"],
                OtrosRecorridos: ["proveedores-anular-pago", "proveedores-anular-anticipo", "proveedores-anular-aplicacion",
                    "proveedores-anular-aplicacion-nc"]),
            new("proveedores-cuenta-corriente", Clave, "Ver lo que le debés a cada proveedor",
                "La lista de Cuentas por pagar, la cuenta corriente de un proveedor y la antigüedad de la deuda.",
                ["deuda", "debo", "le debes", "saldo", "cuenta corriente", "cuentas por pagar", "vencido", "vencidos", "antiguedad",
                 "por pagar", "estado de cuenta"],
                [CuentasVer],
                [CuentasIndex, CuentasEstadoCuenta, CuentasAntiguedad],
                "~/Views/Ayuda/Guias/Proveedores/_CuentaCorriente.cshtml",
                "proveedores-deuda",
                [],
                ["Views/CuentaPorPagar/Index_tw.cshtml", "Views/CuentaPorPagar/EstadoCuenta_tw.cshtml", "Views/CuentaPorPagar/Antiguedad_tw.cshtml",
                 "Services/CuentaPorPagarService.cs"],
                OtrosRecorridos: ["proveedores-cuenta-corriente", "proveedores-antiguedad", "proveedores-imprimir-estado-cuenta",
                    "proveedores-imprimir-orden-pago"]),
            new("proveedores-tesoreria", Clave, "De dónde salió la plata: Pagos hechos",
                "Cuánto salió de cada cuenta de pago en un período, la lista de pagos y adelantos, y en qué se diferencia de la caja de ventas.",
                ["pagos hechos", "tesoreria", "cuenta de pago", "origen de fondos", "banco", "efectivo", "egresos", "periodo", "de donde salio",
                 "resumen", "adelantos"],
                [TesoreriaVer],
                [TesoreriaIndex],
                "~/Views/Ayuda/Guias/Proveedores/_Tesoreria.cshtml",
                "tesoreria-consultar",
                [],
                ["Views/Tesoreria/Index_tw.cshtml", "Views/Tesoreria/_PagosHechosResultados.cshtml",
                 "Services/TesoreriaService.cs (ObtenerResumenAsync, ListarPagosHechosAsync)",
                 "TheBuryProyect.Tests/Integration/AyudaModulosEjemplosTests.cs (el ejemplo)"]),
            // Aparte de la anterior: quien solo ve Tesorería no tiene los botones de configurar (CuentaPorPagarHttpTests lo comprueba en el HTML).
            new("proveedores-origenes-fondos", Clave, "Crear o cambiar una cuenta de pago",
                "Crear la cuenta o la caja de la que sale la plata para pagar, cambiarla, desactivarla o eliminarla.",
                ["cuenta de pago", "cuentas de pago", "origen de fondos", "nueva cuenta", "banco", "cuenta bancaria", "efectivo", "codigo",
                 "desactivar", "eliminar", "tesoreria"],
                [TesoreriaConfigurar],
                [TesoreriaIndex],
                "~/Views/Ayuda/Guias/Proveedores/_OrigenesDeFondos.cshtml",
                "tesoreria-nuevo-origen",
                [],
                ["Views/Tesoreria/Index_tw.cshtml", "Views/Tesoreria/_NuevoOrigenDialogo.cshtml", "Controllers/TesoreriaController.cs",
                 "Services/TesoreriaService.cs (GuardarOrigenAsync, EliminarOrigenAsync)"],
                OtrosRecorridos: ["tesoreria-editar-origen", "tesoreria-desactivar-origen", "tesoreria-eliminar-origen"])
        ];
    }
}
