using System.Reflection;
using TheBuryProject.Controllers;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Contratos de la UI de Órdenes de compra (tickets QA 27 y 29, y el rediseño T9-L4/L5): el cambio de estado pide
/// confirmación y exige su permiso en el servidor, la acción siguiente sale de un solo cálculo (OrdenCompraAccionesUi),
/// y el formulario explica por qué el buscador no ofrece un producto en vez de quedar vacío.
/// </summary>
public class OrdenCompraUiContractTests
{
    [Theory]
    [InlineData(nameof(OrdenCompraController.CambiarEstado), "update")]
    [InlineData(nameof(OrdenCompraController.Create), "create")]
    public void LasAccionesQueEscribenExigenSuPermisoEnElServidor(string accion, string permisoEsperado)
    {
        var metodos = typeof(OrdenCompraController).GetMethods().Where(m => m.Name == accion);

        var permisos = metodos
            .SelectMany(m => m.GetCustomAttributes<PermisoRequeridoAttribute>())
            .Where(a => a.Modulo == "ordenescompra")
            .Select(a => a.Accion)
            .ToList();

        Assert.Contains(permisoEsperado, permisos);
    }

    [Fact]
    public void CambiarElEstadoDesdeElListadoPideConfirmacion()
    {
        var fila = Leer("Views", "OrdenCompra", "_OrdenCompraFila.cshtml");

        Assert.Contains("data-confirm-message", fila);
        // Avanzar no destruye nada: confirmación en tono primario, con título y rótulo propios; cancelar va en rojo.
        Assert.Contains("data-confirm-tone=\"primary\" data-confirm-title=\"@texto\" data-confirm-label=\"@texto\"", fila);
        Assert.Contains("data-confirm-tone=\"danger\" data-confirm-title=\"Cancelar la orden\" data-confirm-label=\"Sí, cancelar la orden\"", fila);
        Assert.Contains("OrdenCompraUiHelper.AvisoCambio(", fila);
    }

    [Fact]
    public void ElAvisoDelCambioDiceQueNoHayVueltaAtrasYCancelarSoloAQuienPuede()
    {
        var conCancelar = OrdenCompraUiHelper.AvisoCambio("OC-1", EstadoOrdenCompra.Enviada, puedeCancelar: true);
        var sinCancelar = OrdenCompraUiHelper.AvisoCambio("OC-1", EstadoOrdenCompra.Enviada, puedeCancelar: false);
        var cancelar = OrdenCompraUiHelper.AvisoCambio("OC-1", EstadoOrdenCompra.Cancelada, puedeCancelar: true);

        // H-01 (D5-A): el circuito solo avanza (OrdenCompraTransiciones); el aviso no promete volver a cambiar el estado.
        Assert.Contains("La orden OC-1 pasa a Enviada. Esto no se puede volver atrás", conCancelar);
        Assert.Contains("podés cancelarla", conCancelar);
        Assert.DoesNotContain("cancelarla", sinCancelar);
        Assert.DoesNotContain("podés cambiar el estado de nuevo", conCancelar);
        Assert.Contains("queda cancelada y no se puede volver atrás", cancelar);
        Assert.Contains("lo ya recibido queda en stock", cancelar);
    }

    // H-19: una sola cuenta de «qué sigue» para el listado, la ficha y el controlador. S-06 y A-2: una enviada ya se recibe; confirmarla
    // o ponerla en tránsito va en «Más».
    [Theory]
    [InlineData(EstadoOrdenCompra.Borrador, AccionOrdenCompra.MarcarEnviada)]
    [InlineData(EstadoOrdenCompra.Enviada, AccionOrdenCompra.Recibir)]
    [InlineData(EstadoOrdenCompra.Confirmada, AccionOrdenCompra.Recibir)]
    [InlineData(EstadoOrdenCompra.EnTransito, AccionOrdenCompra.Recibir)]
    [InlineData(EstadoOrdenCompra.Recibida, AccionOrdenCompra.RegistrarFactura)]
    [InlineData(EstadoOrdenCompra.Cancelada, null)]
    public void LaAccionSiguienteSaleDelEstadoYLosPermisos(EstadoOrdenCompra estado, AccionOrdenCompra? esperada)
    {
        var acciones = OrdenCompraAccionesUi.Para(estado, Todos);

        Assert.Equal(esperada, acciones.Principal);
        // Recibida solo se alcanza registrando la recepción: ningún estado la ofrece como cambio directo.
        Assert.False(acciones.OfreceCambioA(EstadoOrdenCompra.Recibida));
        // D6: Cancelar mientras la orden siga abierta; Eliminar solo en Borrador.
        Assert.Equal(estado is not (EstadoOrdenCompra.Recibida or EstadoOrdenCompra.Cancelada), acciones.Ofrece(AccionOrdenCompra.Cancelar));
        Assert.Equal(estado == EstadoOrdenCompra.Borrador, acciones.Ofrece(AccionOrdenCompra.Eliminar));
        Assert.Equal(estado is EstadoOrdenCompra.Borrador or EstadoOrdenCompra.Enviada, acciones.Ofrece(AccionOrdenCompra.Editar));
        // A-2: se recibe desde Enviada, Confirmada o En tránsito.
        Assert.Equal(estado is EstadoOrdenCompra.Enviada or EstadoOrdenCompra.Confirmada or EstadoOrdenCompra.EnTransito,
            acciones.Ofrece(AccionOrdenCompra.Recibir));
    }

    [Fact]
    public void UnaEnviadaOfreceConfirmarlaEnMasYSeRecibeSinConfirmar()
    {
        var enviada = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Enviada, Todos);
        var confirmada = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Confirmada, Todos);

        Assert.True(OrdenCompraTransiciones.EsValida(EstadoOrdenCompra.Enviada, EstadoOrdenCompra.Recibida));
        Assert.Equal(AccionOrdenCompra.Recibir, enviada.Principal);
        Assert.True(enviada.EsSecundaria(AccionOrdenCompra.MarcarConfirmada));
        Assert.True(confirmada.EsSecundaria(AccionOrdenCompra.MarcarEnTransito));
        // El avance del circuito de envío sigue siendo el mismo: Recibida no es un cambio de estado directo.
        Assert.Equal(EstadoOrdenCompra.Confirmada, OrdenCompraAccionesUi.Avance(EstadoOrdenCompra.Enviada));
        Assert.Equal("Mandar al proveedor", OrdenCompraAccionesUi.Texto(AccionOrdenCompra.MarcarEnviada));
        Assert.Equal("Cancelar la orden", OrdenCompraAccionesUi.Texto(AccionOrdenCompra.Cancelar));
    }

    // S-06: recibida, la acción sale de lo que la orden tiene en Cuentas por pagar: cargar la factura, pagarla o nada.
    [Fact]
    public void RecibidaLaAccionEsCargarLaFacturaPagarlaONada()
    {
        var sinFactura = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Recibida, TodosConPago, FacturacionOrdenCompra.Vacia);
        var conSaldo = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Recibida, TodosConPago, Facturacion((TipoComprobanteProveedor.Factura, 1210m, 1210m)));
        var pagada = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Recibida, TodosConPago, Facturacion((TipoComprobanteProveedor.Factura, 1210m, 0m)));
        var sinPermisoDePago = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Recibida, Todos, Facturacion((TipoComprobanteProveedor.Factura, 1210m, 1210m)));

        Assert.Equal(AccionOrdenCompra.RegistrarFactura, sinFactura.Principal);
        Assert.Equal(AccionOrdenCompra.RegistrarFactura, sinFactura.PrincipalEnListado);
        Assert.Equal(AccionOrdenCompra.Pagar, conSaldo.Principal);
        Assert.Equal(AccionOrdenCompra.Pagar, conSaldo.PrincipalEnListado);
        Assert.Null(pagada.Principal);
        Assert.False(pagada.Ofrece(AccionOrdenCompra.Pagar));
        Assert.Null(sinPermisoDePago.Principal);
        Assert.Equal("Cargar factura", OrdenCompraAccionesUi.TextoEnFila(AccionOrdenCompra.RegistrarFactura));
    }

    [Fact]
    public void SinPermisosLaAccionSiguienteNoSeOfrece()
    {
        var sinRecepcion = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Confirmada, new PermisosOrdenCompraUi(true, false, false, false));
        var soloRecepcion = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Confirmada, new PermisosOrdenCompraUi(false, true, false, false));
        var soloVer = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Enviada, new PermisosOrdenCompraUi(false, false, false, false));
        var recibida = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Recibida, Todos);

        Assert.Equal(AccionOrdenCompra.MarcarEnTransito, sinRecepcion.Principal);
        Assert.False(sinRecepcion.Ofrece(AccionOrdenCompra.Cancelar));
        Assert.Equal(AccionOrdenCompra.Recibir, soloRecepcion.Principal);
        Assert.False(soloRecepcion.Ofrece(AccionOrdenCompra.MarcarEnTransito));
        Assert.Null(soloVer.Principal);
        Assert.False(soloVer.OfreceCambioA(EstadoOrdenCompra.Confirmada));
        // Sin saber qué tiene la orden en Cuentas por pagar (no se leyó), la fila no ofrece cargar la factura como principal: va en «Más».
        Assert.Equal(AccionOrdenCompra.RegistrarFactura, recibida.Principal);
        Assert.Null(recibida.PrincipalEnListado);
        Assert.True(recibida.Ofrece(AccionOrdenCompra.RegistrarFactura));
    }

    [Fact]
    public void LaFichaYElListadoDicenLoQueElSistemaHace()
    {
        var ficha = Leer("Views", "OrdenCompra", "Details_tw.cshtml");
        var js = Leer("wwwroot", "js", "ordencompra-details.js");

        // F5: no hay notificación al proveedor en el circuito de compras.
        Assert.DoesNotContain("notifica al proveedor", ficha);
        // H-20: tilde, miga con nombre accesible, mayúscula inicial y plurales sin «(s)».
        Assert.Contains("aria-label=\"Ruta de navegación\"", ficha);
        Assert.Contains(">Órdenes de compra</a>", ficha);
        Assert.DoesNotContain("Ordenes de Compra", ficha);
        Assert.DoesNotContain("Actualizar Estado", ficha);
        foreach (var texto in new[] { "unidad(es)", "producto(s)", "pendiente(s)", "cancelado(s)", "solicitada(s)" })
        {
            Assert.DoesNotContain(texto, ficha);
            Assert.DoesNotContain(texto, js);
        }
        // H-06: sin el panel «Cambiar estado» con su selector; cada cambio es un botón con su nombre.
        Assert.DoesNotContain("select-estado", ficha);
        Assert.DoesNotContain("Cambiar estado", ficha);
        Assert.Equal("En tránsito", OrdenCompraUiHelper.EstadoNombre(EstadoOrdenCompra.EnTransito));
        // F7: la recepción dice que mueve stock y los diálogos llevan título propio.
        Assert.Contains("al stock de", js);
        Assert.Contains("title: 'Recibir mercadería'", js);
        // Los cambios de estado los confirma csp-actions.js con data-confirm-*, como la fila (purga de Proveedores, D3).
        Assert.Contains("data-confirm-title=\"Cancelar la orden\"", ficha);
        Assert.DoesNotContain("data-oc-aviso", ficha);
        Assert.Contains("no se puede volver atrás", OrdenCompraUiHelper.AvisoCambio("OC-1", EstadoOrdenCompra.Enviada, true));
        // F2: «Recibir todo lo que falta» y el número de unidades pendientes en cada campo.
        Assert.Contains("id=\"btn-recibir-todo\"", ficha);
        Assert.Contains("data-pendiente=\"@pendiente\"", ficha);
    }

    [Fact]
    public void ElFormularioExplicaLosBloqueosEntreProveedorYProducto()
    {
        var js = Leer("wwwroot", "js", "ordencompra-form.js");

        // Aviso fijo cuando ningún proveedor tiene el producto, y detalle de los no asociados en el buscador.
        Assert.Contains("sticky: true", js);
        Assert.Contains("Asociarlos desde el proveedor", js);
        Assert.Contains("noAsociados", js);
        // El aviso fijo ofrece un enlace para resolver el bloqueo y elegir el producto lleva a Cantidad.
        Assert.Contains("hrefLabel: 'Ir a Proveedores'", js);
        Assert.Contains("inpCantidad.focus()", js);
        // H-23: los importes con el formato de todo el sistema.
        Assert.Contains("TheBury.formatCurrency", js);
        Assert.DoesNotContain("function fmt(", js);
    }

    [Fact]
    public void LaOrdenSeArmaSinDejarLaPantalla()
    {
        var vista = Leer("Views", "OrdenCompra", "Create_tw.cshtml");
        var js = Leer("wwwroot", "js", "ordencompra-form.js");

        // S-07: la cantidad y el precio de cada línea se corrigen en la tabla, con los controles de siempre (enteros, importe ambiguo).
        Assert.Contains("id=\"oc-linea-cantidad-${id}\" data-oc-linea=\"cantidad\"", js);
        Assert.Contains("data-rule=\"monto\" type=\"number\" id=\"oc-linea-precio-${id}\"", js);
        // P-17: con un importe sin corregir, el subtotal y el total dicen «—» en lugar de un número falso.
        Assert.Contains("window.montoSinCorregir", js);
        Assert.Contains("pendiente ? '—'", js);
        // OC-11: cambiar de proveedor no borra las líneas: las que no son suyas quedan marcadas.
        Assert.Contains("data-oc-no-asociado", js);
        Assert.DoesNotContain("filas = []", js);
        // S-07: asociar en el lugar solo con permiso para editar proveedores (el servidor pone la dirección) y con antiforgery.
        Assert.Contains("data-oc-asociar-url=\"@(permisos.AsociarProductos ? Url.Action(\"AsociarProducto\", \"OrdenCompra\") : null)\"", vista);
        Assert.Contains("__RequestVerificationToken: token", js);
        Assert.Contains("redirect: 'manual'", js);
        // OC-14: el resumen de errores común también en el navegador.
        Assert.Contains("data-prevent-double-submit data-erp-errores", vista);
        Assert.Contains("<script src=\"~/js/erp-errores.js\"", vista);
        Assert.Contains("form.addEventListener('erp:validar'", js);
        // Cantidad y precio para agregar no son datos de la orden: no se envían ni entran en el resumen.
        Assert.Contains("<form id=\"oc-agregar\" hidden></form>", vista);
        Assert.Contains("id=\"inp-cantidad\" form=\"oc-agregar\"", vista);
        // B-5: el texto del número no cambia.
        Assert.Contains("El número se asigna al guardar.", vista);
    }

    [Theory]
    [InlineData(false, new string[0], false, false)]
    [InlineData(false, new[] { "productos.update" }, true, false)]
    [InlineData(false, new[] { "ordenescompra.create" }, true, false)]
    [InlineData(true, new[] { "ordenescompra.create" }, false, false)]
    [InlineData(true, new[] { "ordenescompra.update" }, true, false)]
    [InlineData(false, new[] { "ordenescompra.update" }, false, false)]
    [InlineData(false, new[] { "proveedores.update" }, false, true)]
    public void ElFormularioOfreceCostoYAsociarSegunLosPermisos(bool esEdicion, string[] permisos, bool verCosto, bool asociar)
    {
        // A-4 (excepción acotada de D7): el costo lo ve quien puede editar productos o quien arma la orden; asociar pide proveedores.update.
        var usuario = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            permisos.Select(p => new System.Security.Claims.Claim("Permission", p)), "test"));

        var resultado = TheBuryProject.ViewModels.OrdenCompraFormularioPermisos.Para(usuario, esEdicion);

        Assert.Equal(verCosto, resultado.VerCosto);
        Assert.Equal(asociar, resultado.AsociarProductos);
    }

    [Fact]
    public void ElAltaNaceEnBorradorOEnviadaSegunLaCasilla()
    {
        var vista = Leer("Views", "OrdenCompra", "Create_tw.cshtml");

        // D3: la casilla va antes del campo oculto con Borrador (sin marcarla, llega solo Borrador).
        var casilla = vista.IndexOf("name=\"Estado\" value=\"@EstadoOrdenCompra.Enviada\"", StringComparison.Ordinal);
        var oculto = vista.IndexOf("<input type=\"hidden\" name=\"Estado\" value=\"@EstadoOrdenCompra.Borrador\" />", StringComparison.Ordinal);
        Assert.True(casilla > 0 && oculto > casilla, "La casilla «Ya se la mandé al proveedor» debe ir antes del oculto con Borrador.");
        Assert.Contains("Ya se la mandé al proveedor", vista);
        Assert.DoesNotContain("asp-items=\"ViewBag.Estados\"", vista);
        // S-07: el proveedor se elige con el buscador común (solo activos), no con un desplegable con todos.
        Assert.Contains("<partial name=\"_BuscadorProveedor\" model=\"buscadorProveedor\" />", vista);
        Assert.Contains("SoloActivos: true", vista);
        Assert.DoesNotContain("<select asp-for=\"ProveedorId\"", vista);
    }

    [Fact]
    public void AgregarProductoSeBloqueaCuandoNingunProveedorLoTieneYElListadoMarcaEntregasVencidas()
    {
        var js = Leer("wwwroot", "js", "ordencompra-form.js");
        var fila = Leer("Views", "OrdenCompra", "_OrdenCompraFila.cshtml");

        Assert.Contains("sinProveedorParaProducto", js);
        Assert.Contains("aria-disabled", js);
        Assert.Contains("OrdenCompraUiHelper.EntregaVencida(", fila);
        Assert.Contains(">Entrega vencida</span>", fila);
    }

    [Fact]
    public void ElNombreAccesibleDeLasAccionesDelListadoContieneSuTextoVisible()
    {
        // WCAG 2.5.3 (axe label-content-name-mismatch): quien dicta por voz dice lo que ve.
        var fila = Leer("Views", "OrdenCompra", "_OrdenCompraFila.cshtml");

        // El rótulo y el nombre accesible salen del mismo texto (OrdenCompraAccionesUi).
        Assert.Contains("aria-label=\"@OrdenCompraAccionesUi.Texto(AccionOrdenCompra.Recibir) de la orden @Model.Numero\">@OrdenCompraAccionesUi.Texto(AccionOrdenCompra.Recibir)</a>", fila);
        Assert.Contains("aria-label=\"@OrdenCompraAccionesUi.TextoEnFila(AccionOrdenCompra.RegistrarFactura) de la orden @Model.Numero\">@OrdenCompraAccionesUi.TextoEnFila(AccionOrdenCompra.RegistrarFactura)</a>", fila);
        Assert.Equal("Recibir mercadería", OrdenCompraAccionesUi.Texto(AccionOrdenCompra.Recibir));
        Assert.Contains("aria-label=\"@texto: orden @Model.Numero\">@texto</button>", fila);
        Assert.Contains("aria-label=\"Ver orden @Model.Numero\">Ver</a>", fila);
        Assert.Contains("@Model.TotalRecibido de @Model.TotalItems unidades recibidas", fila);
        Assert.DoesNotContain("recib.<", fila);
    }

    [Theory]
    [InlineData(EstadoOrdenCompra.Confirmada, 0, 20, "Confirmada", "Falta todo (0 de 20).")]
    [InlineData(EstadoOrdenCompra.Enviada, 0, 20, "Enviada", "Falta todo (0 de 20).")]
    [InlineData(EstadoOrdenCompra.EnTransito, 10, 20, "Recibida en parte (10 de 20)", "Llegaron 10 de 20; faltan 10.")]
    [InlineData(EstadoOrdenCompra.Confirmada, 1, 20, "Recibida en parte (1 de 20)", "Llegó 1 de 20; faltan 19.")]
    [InlineData(EstadoOrdenCompra.EnTransito, 19, 20, "Recibida en parte (19 de 20)", "Llegaron 19 de 20; falta 1.")]
    [InlineData(EstadoOrdenCompra.Cancelada, 1, 20, "Cancelada", "Llegó 1 de 20 antes de cancelarla; lo demás ya no se recibe.")]
    [InlineData(EstadoOrdenCompra.Recibida, 20, 20, "Recibida", "Llegó todo (20 de 20).")]
    [InlineData(EstadoOrdenCompra.Cancelada, 5, 20, "Cancelada", "Llegaron 5 de 20 antes de cancelarla; lo demás ya no se recibe.")]
    [InlineData(EstadoOrdenCompra.Cancelada, 0, 20, "Cancelada", "Se canceló sin recibir nada.")]
    [InlineData(EstadoOrdenCompra.Borrador, 0, 20, "Borrador", "Se pidieron 20.")]
    [InlineData(EstadoOrdenCompra.Borrador, 0, 1, "Borrador", "Se pidió 1.")]
    public void LaRecepcionEnParteSeVeConSusNumeros(EstadoOrdenCompra estado, int recibidas, int pedidas, string textoEstado, string mercaderia)
    {
        // P-29: «En tránsito» con la mitad recibida no decía cuánto llegó. OC-15: lo que ya llegó nunca se lee «Todavía no se recibió».
        Assert.Equal(textoEstado, OrdenCompraUiHelper.EstadoTexto(estado, recibidas, pedidas));
        Assert.Equal(mercaderia, RecorridoOrdenCompra.TextoMercaderia(estado, recibidas, pedidas, fechaRecepcion: null));
        Assert.DoesNotContain("Todavía no se recibió", mercaderia);
    }

    [Fact]
    public void ConTodoRecibidoElRecorridoDiceLaFechaDeRecepcion()
    {
        Assert.Equal("Llegó todo (20 de 20) el 15/12/2026.",
            RecorridoOrdenCompra.TextoMercaderia(EstadoOrdenCompra.Recibida, 20, 20, new DateTime(2026, 12, 15)));
    }

    // S-05: el recorrido de la ficha. Un solo paso actual; cada paso dice su estado con palabras; sin Cuentas por pagar, «Lo carga
    // Administración».
    [Fact]
    public void ElRecorridoMarcaElPasoActualYDiceCadaEstado()
    {
        var emision = new DateTime(2026, 12, 1);

        var borrador = RecorridoOrdenCompra.De(EstadoOrdenCompra.Borrador, emision, null, 0, 10, FacturacionOrdenCompra.Vacia);
        Assert.Equal(1, borrador.Actual);
        Assert.Equal("Emitida el 01/12/2026. Falta mandársela al proveedor.", borrador.Paso(1).Detalle);
        Assert.Equal("Falta", borrador.Paso(2).EstadoTexto);

        var enviada = RecorridoOrdenCompra.De(EstadoOrdenCompra.Enviada, emision, null, 0, 10, FacturacionOrdenCompra.Vacia);
        Assert.Equal(2, enviada.Actual);
        Assert.Equal("Hecho", enviada.Paso(1).EstadoTexto);
        Assert.Equal("Falta", enviada.Paso(3).EstadoTexto);

        var enParte = RecorridoOrdenCompra.De(EstadoOrdenCompra.EnTransito, emision, null, 4, 10, FacturacionOrdenCompra.Vacia);
        Assert.Equal(2, enParte.Actual);
        Assert.Equal("Llegaron 4 de 10; faltan 6.", enParte.Paso(2).Detalle);

        var recibida = RecorridoOrdenCompra.De(EstadoOrdenCompra.Recibida, emision, emision.AddDays(3), 10, 10, FacturacionOrdenCompra.Vacia);
        Assert.Equal(3, recibida.Actual);
        Assert.Equal("Todavía no se cargó la factura.", recibida.Paso(3).Detalle);

        var conSaldo = RecorridoOrdenCompra.De(EstadoOrdenCompra.Recibida, emision, emision, 10, 10,
            Facturacion((TipoComprobanteProveedor.Factura, 1210m, 210m)));
        Assert.Equal(4, conSaldo.Actual);
        Assert.Equal("Hecho", conSaldo.Paso(3).EstadoTexto);
        Assert.Equal("Se deben $ 210,00.", conSaldo.Paso(4).Detalle);

        var pagada = RecorridoOrdenCompra.De(EstadoOrdenCompra.Recibida, emision, emision, 10, 10,
            Facturacion((TipoComprobanteProveedor.Factura, 1210m, 0m)));
        Assert.Null(pagada.Actual);
        Assert.Equal("Pagada: no se debe nada.", pagada.Paso(4).Detalle);

        var cancelada = RecorridoOrdenCompra.De(EstadoOrdenCompra.Cancelada, emision, null, 0, 10, FacturacionOrdenCompra.Vacia);
        Assert.Null(cancelada.Actual);
        Assert.Equal("Cancelada", cancelada.Paso(2).EstadoTexto);
        Assert.Equal("No lleva: no llegó nada.", cancelada.Paso(3).Detalle);
        Assert.Equal("No hay nada que pagar.", cancelada.Paso(4).Detalle);

        var canceladaEnParte = RecorridoOrdenCompra.De(EstadoOrdenCompra.Cancelada, emision, null, 4, 10, FacturacionOrdenCompra.Vacia);
        Assert.Equal("No se cargó la factura.", canceladaEnParte.Paso(3).Detalle);
        Assert.Equal("No hay factura para pagar.", canceladaEnParte.Paso(4).Detalle);
        Assert.Equal("Cancelada", canceladaEnParte.Paso(4).EstadoTexto);

        var sinCuentasPorPagar = RecorridoOrdenCompra.De(EstadoOrdenCompra.Recibida, emision, emision, 10, 10, facturacion: null);
        Assert.Null(sinCuentasPorPagar.Actual);
        Assert.Equal("Lo carga Administración.", sinCuentasPorPagar.Paso(3).Detalle);
        Assert.Equal("Lo carga Administración.", sinCuentasPorPagar.Paso(4).Detalle);
        Assert.Null(sinCuentasPorPagar.Paso(3).EstadoTexto);
    }

    [Fact]
    public void LaFacturacionRestaLasNotasDeCreditoYPagaLaPrimeraConSaldo()
    {
        var f = Facturacion(
            (TipoComprobanteProveedor.Factura, 1000m, 0m),
            (TipoComprobanteProveedor.NotaDebito, 100m, 100m),
            (TipoComprobanteProveedor.NotaCredito, 50m, 50m));

        Assert.Equal(1050m, f.Facturado);
        Assert.Equal(100m, f.Saldo);
        Assert.Equal(TipoComprobanteProveedor.NotaDebito, f.APagar!.Tipo);
        Assert.False(f.Pagada);
        Assert.False(FacturacionOrdenCompra.Vacia.TieneComprobante);
        Assert.False(FacturacionOrdenCompra.Vacia.Pagada);
    }

    // S-05: si la factura no coincide con la orden ni con lo recibido, la ficha avisa y no bloquea. Sin ver el costo (A-4), sin el
    // importe de la orden.
    [Fact]
    public void ElAvisoDeComparacionSaleSoloSiNoCoincide()
    {
        var factura = Facturacion((TipoComprobanteProveedor.Factura, 1500m, 1500m));
        var dos = Facturacion((TipoComprobanteProveedor.Factura, 700m, 700m), (TipoComprobanteProveedor.Factura, 800m, 800m));

        Assert.Null(RecorridoOrdenCompra.AvisoComparacion(null, 1000m, 1000m, verCosto: true));
        Assert.Null(RecorridoOrdenCompra.AvisoComparacion(FacturacionOrdenCompra.Vacia, 1000m, 1000m, verCosto: true));
        Assert.Null(RecorridoOrdenCompra.AvisoComparacion(factura, 1500m, 700m, verCosto: true));
        // Coincide con lo recibido (una recepción en parte, facturada en parte).
        Assert.Null(RecorridoOrdenCompra.AvisoComparacion(factura, 3000m, 1500m, verCosto: true));
        Assert.Equal("La factura suma $ 1.500,00 y la orden $ 1.000,00. Revisá si corresponde a esta orden.",
            RecorridoOrdenCompra.AvisoComparacion(factura, 1000m, 1000m, verCosto: true));
        Assert.Equal("Los comprobantes suman $ 1.500,00 y la orden $ 1.000,00. Revisá si corresponde a esta orden.",
            RecorridoOrdenCompra.AvisoComparacion(dos, 1000m, 1000m, verCosto: true));
        var sinCosto = RecorridoOrdenCompra.AvisoComparacion(factura, 1000m, 1000m, verCosto: false);
        Assert.Equal("La factura suma $ 1.500,00 y no coincide con el total de la orden. Revisá si corresponde a esta orden.", sinCosto);
        Assert.DoesNotContain("1.000", sinCosto);
    }

    [Fact]
    public void LoRecibidoSeValuaAlPrecioDeLaOrdenConSuDescuento()
    {
        var detalles = new List<OrdenCompraDetalleViewModel>
        {
            new() { Cantidad = 10, CantidadRecibida = 4, PrecioUnitario = 100m },
            new() { Cantidad = 5, CantidadRecibida = 7, PrecioUnitario = 20m }
        };

        // (4 × 100 + 5 × 20) = 500 de 1100 de subtotal; total 990 (10 % de descuento): 450.
        Assert.Equal(450m, OrdenCompraUiHelper.ImporteRecibido(detalles, subtotal: 1100m, total: 990m));
        Assert.Equal(0m, OrdenCompraUiHelper.ImporteRecibido(detalles, subtotal: 0m, total: 0m));
    }

    // A-4: el costo se ve con productos.update O con ordenescompra.create; quien solo ve órdenes, no.
    [Theory]
    [InlineData(new[] { "ordenescompra.view" }, false)]
    [InlineData(new[] { "ordenescompra.view", "ordenescompra.update", "ordenescompra.receive" }, false)]
    [InlineData(new[] { "ordenescompra.view", "ordenescompra.create" }, true)]
    [InlineData(new[] { "ordenescompra.view", "productos.update" }, true)]
    public void ElCostoDeLaOrdenSeVeConProductosUpdateOCrearOrdenes(string[] permisos, bool ve)
    {
        var usuario = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            permisos.Select(p => new System.Security.Claims.Claim("Permission", p)), authenticationType: "Prueba"));

        Assert.Equal(ve, PermisosOrdenCompraUi.PuedeVerCosto(usuario));
        Assert.Equal(ve, PermisosOrdenCompraUi.De(usuario).VerCosto);
    }

    [Fact]
    public void LaFichaElListadoYLaImpresionMuestranLaRecepcionEnParte()
    {
        // La impresión es la misma ficha (window.print), así que el estado impreso sale del mismo cálculo.
        var ficha = Leer("Views", "OrdenCompra", "Details_tw.cshtml");
        var fila = Leer("Views", "OrdenCompra", "_OrdenCompraFila.cshtml");

        Assert.Contains("OrdenCompraUiHelper.EstadoTexto(Model.Estado, totalRecibidas, totalUnidades)", ficha);
        // OC-15: la fecha de recepción se muestra solo si la hay; lo recibido en parte lo dice el recorrido.
        Assert.Contains("@if (Model.FechaRecepcion.HasValue)", ficha);
        Assert.DoesNotContain("Todavía no se recibió", ficha);
        Assert.Contains("<partial name=\"_OcFichaRecorrido\" model=\"recorridoVista\" />", ficha);
        Assert.Contains("OrdenCompraUiHelper.EstadoTexto(Model.Estado, Model.TotalRecibido, Model.TotalItems)", fila);
    }

    [Fact]
    public void LaFechaDeEmisionAceptaLoMismoQueElServidor()
    {
        // P-18: la vista ya no fija el mínimo en hoy (data-fecha="hoy"); sus límites son los de OrdenCompraViewModel.Validate.
        var vista = Leer("Views", "OrdenCompra", "Create_tw.cshtml");
        Assert.Contains("data-fecha=\"hoy-libre\" asp-for=\"FechaEmision\" min=\"@emisionMinima\" max=\"@emisionMaxima\"", vista);
        Assert.Contains("OrdenCompraUiHelper.FechaEmisionMaxima(Reloj.AhoraUtc)", vista);
        Assert.Contains("id=\"FechaEmision-error\"", vista);

        var ahora = DateTime.UtcNow;
        var maxima = OrdenCompraUiHelper.FechaEmisionMaxima(ahora);
        Assert.Equal(new DateTime(2000, 1, 1), OrdenCompraUiHelper.FechaEmisionMinima);
        Assert.Empty(ErroresDeEmision(OrdenCompraUiHelper.FechaEmisionMinima));
        Assert.Empty(ErroresDeEmision(maxima));
        Assert.NotEmpty(ErroresDeEmision(OrdenCompraUiHelper.FechaEmisionMinima.AddDays(-1)));
        Assert.NotEmpty(ErroresDeEmision(maxima.AddDays(1)));
    }

    [Fact]
    public void ElAltaAvisaAntesDePerderLoCargadoYNoCorrigeSola()
    {
        var vista = Leer("Views", "OrdenCompra", "Create_tw.cshtml");
        var js = Leer("wwwroot", "js", "ordencompra-form.js");

        // P-05: «Cancelar» y la ruta preguntan antes de salir con productos cargados. OC-11: «Elegir otro proveedor» ya no sale de la
        // pantalla (muestra el buscador en el lugar y las líneas quedan).
        Assert.Contains("<button type=\"button\" class=\"erp-enlace oc-alta__otro\" data-oc-elegir-otro", vista);
        Assert.DoesNotContain("@elegirOtro", vista);
        Assert.Contains("class=\"btn-erp-ghost\" data-oc-salir>Cancelar</a>", vista);
        Assert.Contains("class=\"erp-enlace\" data-oc-salir>Órdenes de compra</a>", vista);
        // «‹ Volver a …» de arriba (Shared/_Volver) también pregunta: el aviso lo reconoce por data-erp-volver.
        Assert.Contains("<partial name=\"_Volver\" />", vista);
        Assert.Contains("a[data-erp-volver]", js);
        Assert.Contains("confirmLabel: 'Salir sin guardar', cancelLabel: 'Seguir editando'", js);
        Assert.Contains("'beforeunload'", js);
        Assert.Contains("target=\"_blank\" rel=\"noopener\"", js);
        // P-19: el descuento mayor que el subtotal se avisa junto al campo.
        Assert.Contains("id=\"oc-descuento-aviso\" class=\"erp-campo__error\"", vista);
        // Catálogo A-2: las advertencias del alta no se borran solas.
        Assert.Contains("TheBury.esAvisoPersistente", js);
        Assert.DoesNotContain("4500", js);
    }

    [Fact]
    public void LaRecepcionNoCambiaLasCantidadesEscritas()
    {
        // P-15: lo que no se puede recibir se avisa junto a su campo; ya no se reescribe con el máximo ni con 0.
        var ficha = Leer("Views", "OrdenCompra", "Details_tw.cshtml");
        var js = Leer("wwwroot", "js", "ordencompra-details.js");

        Assert.Contains("data-oc-error=\"oc-recibo-error-@i\"", ficha);
        Assert.Contains("<p id=\"oc-recibo-error-@i\" class=\"erp-campo__error oc-recibo__error\"></p>", ficha);
        Assert.DoesNotContain("input.value = String(value)", js);
        Assert.DoesNotContain("clamped", js);
        Assert.Contains("cancelLabel: 'Seguir recibiendo'", js);
    }

    [Fact]
    public void ElListadoTieneElFormatoDeClientes()
    {
        // Pedido del propietario (2026-12-31): las tablas de Proveedores con el formato de la de Clientes.
        var index = Leer("Views", "OrdenCompra", "Index_tw.cshtml");
        var resultados = Leer("Views", "OrdenCompra", "_OrdenesResultados.cshtml");
        var servicio = Leer("Services", "OrdenCompraService.cs");

        // Las pestañas del módulo en la tarjeta del listado, salvo en la ficha del proveedor (su encabezado manda).
        Assert.Contains("ViewData[\"SinBarraModulo\"] = true;", index);
        Assert.Contains("enContexto ? null : NavegacionModulos.Barra(User, \"OrdenCompra\", \"Index\")", index);
        Assert.Contains("<partial name=\"_ModuloTabsNav\" model=\"barra\" />", index);
        // La lupa adentro del campo y ningún botón «Buscar»: el único envío del formulario es «Aplicar filtros».
        Assert.Contains("<div class=\"erp-listado__campo\">", index);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(index, "type=\"submit\""));
        Assert.Contains("<span class=\"erp-listado__texto-largo\">Más filtros</span><span class=\"erp-listado__texto-corto\">Filtros</span>", index);
        // OC-04: el proveedor se busca (Shared/_BuscadorProveedor), no se elige de un desplegable con todos; el nombre lo pone el servidor.
        Assert.Contains("<partial name=\"_BuscadorProveedor\"", index);
        Assert.Contains("new BuscadorProveedorVista(\"oc-filtro-proveedor\", \"ProveedorId\", filtro.ProveedorId, Model.ProveedorFiltroNombre, Requerido: false)", index);
        Assert.DoesNotContain("Model.Proveedores", index);
        Assert.DoesNotContain("<select id=\"oc-filtro-proveedor\"", index);
        Assert.Contains("Proveedor: @(Model.ProveedorFiltroNombre ?? \"elegido\")", resultados);
        // OC-01/OC-05: «Para facturar», con su cantidad, para quien ve Cuentas por pagar.
        Assert.Contains("(VistaOrdenesCompra.ParaFacturar, \"Para facturar\")", resultados);
        Assert.Contains("data-ayuda-ancla=\"compras-para-facturar\"", resultados);
        Assert.Contains("var veFacturas = Model.Facturacion is not null;", resultados);

        // El conteo siempre a la vista, con un «×» por cada filtro que OrdenCompraService aplica.
        Assert.Contains("<p id=\"ordenes-conteo\" class=\"erp-listado__aplicados erp-listado__conteo\" role=\"status\">", resultados);
        foreach (var filtro in new[] { "SearchTerm", "ProveedorId", "MarcaId", "ProductoTerm", "FechaDesde", "FechaHasta", "SoloVencidas", "Estado" })
        {
            Assert.Contains($"<a class=\"erp-listado__quitar\" href=\"@Enlace((\"{filtro}\", null))\"", resultados);
        }

        // Los encabezados ordenan solo por lo que el servidor ya ordena.
        Assert.Contains("<caption class=\"sr-only\">", resultados);
        var ordenados = System.Text.RegularExpressions.Regex.Matches(resultados, "Ordenar\\(\"(?<campo>\\w+)\"")
            .Select(m => m.Groups["campo"].Value)
            .ToList();
        Assert.Equal(new[] { "numero", "fechaemision", "proveedor", "estado", "total" }, ordenados);
        foreach (var campo in ordenados)
        {
            Assert.Contains($"\"{campo}\" => desc", servicio);
        }
    }

    [Fact]
    public void LasTablasDeProductosDeLaFichaYDelAltaSonLasDeClientes()
    {
        var ficha = Leer("Views", "OrdenCompra", "Details_tw.cshtml");
        var alta = Leer("Views", "OrdenCompra", "Create_tw.cshtml");
        var js = Leer("wwwroot", "js", "ordencompra-form.js");

        foreach (var vista in new[] { ficha, alta })
        {
            Assert.Contains("<link rel=\"stylesheet\" href=\"~/css/erp-listado.css\"", vista);
            Assert.Contains("class=\"erp-listado__region\" role=\"region\"", vista);
            Assert.Contains("class=\"erp-tabla erp-listado__tabla", vista);
            Assert.Contains("<caption class=\"sr-only\">", vista);
            // Las filas tienen campos: la capa de erp-listado__numero sobre la fila los taparía.
            Assert.DoesNotContain("class=\"erp-listado__numero", vista);
        }
        Assert.DoesNotContain("class=\"erp-listado__numero", js);
        Assert.Contains("<span class=\"erp-listado__cliente\">${esc(fila.nombre)}</span>", js);
        Assert.Contains("<span class=\"erp-listado__total\">${money(fila.subtotal)}</span>", js);
        Assert.Contains("<span class=\"erp-listado__cliente\">@d.ProductoNombre</span>", ficha);

        // La tabla es lo último de su sección (llega de borde a borde): el formulario de la recepción, que solo lleva campos
        // ocultos, va antes y no ocupa lugar; los campos «Recibo ahora» siguen asociados con form="form-recepcionar".
        var formulario = ficha.IndexOf("id=\"form-recepcionar\" data-prevent-double-submit hidden>", StringComparison.Ordinal);
        var tabla = ficha.IndexOf("class=\"erp-listado__region\"", StringComparison.Ordinal);
        Assert.True(formulario > 0 && tabla > formulario, "El formulario de la recepción debe ir antes de la tabla de productos.");
        Assert.Contains("<input type=\"number\" form=\"form-recepcionar\"", ficha);
    }

    // S-13 (tanda 2 de Proveedores): «Más» no ofrece lo que el servidor rechaza. Cancelar va por CambiarEstado, que pide
    // ordenescompra.update además de cancel; registrar la factura abre Cuentas por pagar, que pide cuentasporpagar.view además de
    // createinvoice (PermisoRequerido se exige en el controlador y en la acción).
    [Fact]
    public void CancelarSeOfreceSoloConLosDosPermisosQuePideElServidor()
    {
        var soloCancelar = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Enviada, new PermisosOrdenCompraUi(false, false, true, false));
        var editarYCancelar = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Enviada, new PermisosOrdenCompraUi(true, false, true, false));
        var borradorSoloCancelar = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Borrador, new PermisosOrdenCompraUi(false, false, true, false));

        Assert.False(soloCancelar.Ofrece(AccionOrdenCompra.Cancelar));
        Assert.True(editarYCancelar.Ofrece(AccionOrdenCompra.Cancelar));
        // Eliminar es la acción Delete, que pide solo ordenescompra.cancel.
        Assert.True(borradorSoloCancelar.Ofrece(AccionOrdenCompra.Eliminar));
        Assert.False(borradorSoloCancelar.Ofrece(AccionOrdenCompra.Cancelar));
    }

    [Theory]
    [InlineData(new[] { "cuentasporpagar.createinvoice" }, false)]
    [InlineData(new[] { "cuentasporpagar.view" }, false)]
    [InlineData(new[] { "cuentasporpagar.view", "cuentasporpagar.createinvoice" }, true)]
    public void RegistrarLaFacturaPideVerCuentasPorPagar(string[] permisos, bool ofrece)
    {
        var usuario = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            permisos.Select(p => new System.Security.Claims.Claim("Permission", p)), authenticationType: "Prueba"));

        Assert.Equal(ofrece, PermisosOrdenCompraUi.De(usuario).RegistrarFactura);
        Assert.Equal(ofrece, OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Recibida, PermisosOrdenCompraUi.De(usuario))
            .Ofrece(AccionOrdenCompra.RegistrarFactura));
    }

    // P-32: con «Cancelar la orden» y «Eliminar» juntos (un borrador), cada uno dice en qué se diferencia; si no, nada. En la ficha,
    // «Cancelar la orden» está a la vista (D6 A) y la diferencia la dice Eliminar, en «Más».
    [Fact]
    public void CancelarYEliminarJuntosDicenEnQueSeDiferencian()
    {
        var borrador = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Borrador, Todos);
        var enviada = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Enviada, Todos);
        var borradorSinEditar = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Borrador, new PermisosOrdenCompraUi(false, false, true, false));

        Assert.Equal("Queda en el historial como cancelada", borrador.Diferencia(AccionOrdenCompra.Cancelar));
        Assert.Equal("Se borra sin dejar registro", borrador.Diferencia(AccionOrdenCompra.Eliminar));
        Assert.Null(borrador.Diferencia(AccionOrdenCompra.Editar));
        Assert.Null(enviada.Diferencia(AccionOrdenCompra.Cancelar));
        Assert.Null(borradorSinEditar.Diferencia(AccionOrdenCompra.Eliminar));

        var fila = Leer("Views", "OrdenCompra", "_OrdenCompraFila.cshtml");
        Assert.Contains("Cancelar la orden <span class=\"oc-menu__nota\">@notaCancelar</span>", fila);
        foreach (var vista in new[] { "_OrdenCompraFila.cshtml", "Details_tw.cshtml" })
            Assert.Contains("Eliminar <span class=\"oc-menu__nota\">@notaEliminar</span>", Leer("Views", "OrdenCompra", vista));
        var ficha = Leer("Views", "OrdenCompra", "Details_tw.cshtml");
        Assert.Contains("id=\"form-cancelar-orden\"", ficha);
        Assert.Contains("data-ayuda-ancla=\"compras-cancelar-ficha\"", ficha);
        Assert.Contains(".oc-menu__nota:empty", Leer("wwwroot", "css", "ordencompra-module.css"));
    }

    // S-11: qué dirección es una pantalla de la orden (no se vuelve ahí después de eliminarla) y adónde volvía.
    [Theory]
    [InlineData("/OrdenCompra/Details/7", 7, true)]
    [InlineData("/ordencompra/details/7?returnUrl=%2FOrdenCompra", 7, true)]
    [InlineData("/OrdenCompra/Edit/7", 7, true)]
    [InlineData("/OrdenCompra/Delete/7", 7, true)]
    [InlineData("/OrdenCompra/Details?id=7", 7, true)]
    [InlineData("/OrdenCompra/Details/70", 7, false)]
    [InlineData("/OrdenCompra?SearchTerm=7", 7, false)]
    [InlineData("/Proveedor/Details/7", 7, false)]
    [InlineData(null, 7, false)]
    public void EsDeLaOrden_ReconoceSusPantallas(string? url, int id, bool esperado)
    {
        Assert.Equal(esperado, OrdenCompraUiHelper.EsDeLaOrden(url, id));
    }

    [Fact]
    public void LaVueltaDeUnaPantallaYSuTexto()
    {
        Assert.Equal("/OrdenCompra?SearchTerm=abc&Estado=1",
            OrdenCompraUiHelper.VueltaDe("/OrdenCompra/Details/7?returnUrl=%2FOrdenCompra%3FSearchTerm%3Dabc%26Estado%3D1"));
        Assert.Null(OrdenCompraUiHelper.VueltaDe("/OrdenCompra/Details/7"));

        // La pestaña de la ficha del proveedor nombra al proveedor; el listado general usa el texto por destino (VueltaAlLugar).
        Assert.Equal("Volver a las órdenes de Abastecedora S.A.",
            OrdenCompraUiHelper.TextoVuelta("/OrdenCompra?ProveedorId=3&FichaProveedor=true", "Abastecedora S.A."));
        Assert.Equal("Volver a las órdenes del proveedor", OrdenCompraUiHelper.TextoVuelta("/OrdenCompra/Index?ProveedorId=3&FichaProveedor=True"));
        Assert.Null(OrdenCompraUiHelper.TextoVuelta("/OrdenCompra?ProveedorId=3", "Abastecedora S.A."));
        Assert.Null(OrdenCompraUiHelper.TextoVuelta("/Proveedor/Details/3?FichaProveedor=true"));
    }

    private static List<System.ComponentModel.DataAnnotations.ValidationResult> ErroresDeEmision(DateTime fecha)
    {
        var modelo = new TheBuryProject.ViewModels.OrdenCompraViewModel { FechaEmision = fecha };
        return modelo.Validate(new System.ComponentModel.DataAnnotations.ValidationContext(modelo))
            .Where(r => r.MemberNames.Contains(nameof(modelo.FechaEmision)))
            .ToList();
    }

    private static readonly PermisosOrdenCompraUi Todos = new(Actualizar: true, Recepcionar: true, Cancelar: true, RegistrarFactura: true);

    private static readonly PermisosOrdenCompraUi TodosConPago = Todos with { VerFacturas = true, Pagar = true, VerCosto = true };

    private static FacturacionOrdenCompra Facturacion(params (TipoComprobanteProveedor Tipo, decimal Total, decimal Saldo)[] comprobantes) =>
        new(comprobantes.Select((c, i) => new ComprobanteDeOrdenCompra(i + 1, 1, 1, c.Tipo, $"0001-{i + 1:D8}", new DateTime(2026, 12, 1).AddDays(i),
            c.Total, c.Saldo, c.Saldo == 0m ? EstadoComprobanteProveedor.Pagado : EstadoComprobanteProveedor.Pendiente)));

    private static string Leer(params string[] segmentos)
    {
        var ruta = Path.Combine(new[] { FindRepoRoot() }.Concat(segmentos).ToArray());
        return File.ReadAllText(ruta);
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current != null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TheBuryProyect.csproj")))
                return current.FullName;
            current = current.Parent;
        }

        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio a partir de AppContext.BaseDirectory.");
    }
}
