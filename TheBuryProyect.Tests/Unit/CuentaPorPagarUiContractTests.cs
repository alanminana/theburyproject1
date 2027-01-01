using System.Text.RegularExpressions;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// D-03: contrato estático de las pantallas de cuentas por pagar (antiforgery, ARIA, formato argentino,
/// permiso por acción, sin lógica de negocio en controller/Razor/JS).
/// </summary>
public class CuentaPorPagarUiContractTests
{
    private static string Leer(params string[] partes) =>
        File.ReadAllText(Path.Combine(new[] { FindRepoRoot() }.Concat(partes).ToArray()));

    private static readonly string[] Vistas =
    {
        "Index_tw", "Detalle_tw", "Crear_tw", "Pagar_tw", "Pago_tw", "ImputarNotaCredito_tw", "EstadoCuenta_tw", "Antiguedad_tw"
    };

    [Fact]
    public void TodoPostDelControllerTieneAntiforgeryYPermisoPropio()
    {
        var codigo = Leer("Controllers", "CuentaPorPagarController.cs");
        var bloques = Regex.Split(codigo, @"\[HttpPost\]").Skip(1).ToList();

        Assert.Equal(10, bloques.Count); // Crear, Anular, Pagar, AnularPago, ImputarNotaCredito, AnularImputacionNotaCredito + Anticipar, AnularAnticipo, AplicarAnticipo, AnularAplicacionAnticipo
        foreach (var bloque in bloques)
        {
            var cabecera = bloque[..bloque.IndexOf("public async", StringComparison.Ordinal)];
            Assert.Contains("[ValidateAntiForgeryToken]", cabecera);
            Assert.Contains("[PermisoRequerido(Modulo = \"cuentasporpagar\"", cabecera);
        }
    }

    [Fact]
    public void LosPermisosSeparanRegistrarComprobantesPagarYAnular()
    {
        var codigo = Leer("Controllers", "CuentaPorPagarController.cs").Replace("\r\n", "\n");

        Assert.Contains("[PermisoRequerido(Modulo = \"cuentasporpagar\", Accion = \"view\")]\n    public class CuentaPorPagarController", codigo);
        foreach (var (accion, permiso) in new[]
                 {
                     ("Crear", "createinvoice"), ("Pagar", "pay"), ("ImputarNotaCredito", "pay"),
                     ("Anular", "cancel"), ("AnularPago", "cancel"), ("AnularImputacionNotaCredito", "cancel"),
                     ("Anticipar", "pay"), ("AplicarAnticipo", "pay"), ("AnularAnticipo", "cancel"), ("AnularAplicacionAnticipo", "cancel")
                 })
        {
            var patron = new Regex($@"Accion = ""{permiso}""\)\]\s+public async Task<IActionResult> {accion}\(");
            Assert.True(patron.IsMatch(codigo), $"{accion} debe exigir cuentasporpagar.{permiso}.");
        }
    }

    [Fact]
    public void ElControllerNoContieneLogicaDeNegocio()
    {
        var codigo = Leer("Controllers", "CuentaPorPagarController.cs");

        Assert.DoesNotContain("AppDbContext", codigo);
        Assert.DoesNotContain("decimal.Round", codigo);
        Assert.DoesNotContain("Math.Round", codigo);
    }

    [Theory]
    [InlineData("Crear_tw")]
    [InlineData("Pagar_tw")]
    [InlineData("ImputarNotaCredito_tw")]
    public void LosFormulariosDeEscrituraSonPostConAntiforgery(string vista)
    {
        var html = Leer("Views", "CuentaPorPagar", vista + ".cshtml");

        Assert.Contains("method=\"post\"", html);
        // El tag helper de form agrega el token cuando hay asp-action; no debe haber formularios POST con action escrita a mano.
        Assert.DoesNotContain("<form action=", html);
        Assert.DoesNotContain("asp-antiforgery=\"false\"", html);
    }

    [Fact]
    public void LaAnulacionPideMotivoObligatorioYUsaFormularioConAntiforgery()
    {
        var html = Leer("Views", "CuentaPorPagar", "_CxpAnular.cshtml");

        Assert.Contains("name=\"motivo\"", html);
        Assert.Contains("required", html);
        Assert.Contains("method=\"post\"", html);
        Assert.Contains("<label", html);
    }

    [Theory]
    [InlineData("Index_tw")]
    [InlineData("Detalle_tw")]
    [InlineData("Pagar_tw")]
    [InlineData("Pago_tw")]
    [InlineData("ImputarNotaCredito_tw")]
    [InlineData("EstadoCuenta_tw")]
    [InlineData("Antiguedad_tw")]
    public void LasTablasTienenRegionConNombreAccesibleYEncabezadosConScope(string vista)
    {
        var html = ConParciales(vista);

        Assert.Contains("role=\"region\"", html);
        Assert.Contains("aria-label=", html);
        Assert.Contains("tabindex=\"0\"", html);
        Assert.Contains("<th scope=\"col\"", html);
        Assert.DoesNotContain("<th class=", html);
    }

    [Fact]
    public void LosListadosTienenEstadoVacioYLosFiltrosEstanEtiquetados()
    {
        var index = Leer("Views", "CuentaPorPagar", "Index_tw.cshtml");

        // El estado vacío está en la región de resultados (_CxpResultados), la que reemplaza la búsqueda en vivo.
        Assert.Contains("data-cxp-vacio", ConParciales("Index_tw"));
        foreach (var id in new[] { "f-proveedor", "f-tipo", "f-estado", "f-busqueda", "f-desde", "f-hasta" })
        {
            Assert.Contains($"for=\"{id}\"", index);
            Assert.Contains($"id=\"{id}\"", index);
        }

        foreach (var vista in new[] { "Pagar_tw", "ImputarNotaCredito_tw", "EstadoCuenta_tw", "Antiguedad_tw" })
            Assert.Contains("data-cxp-vacio", Leer("Views", "CuentaPorPagar", vista + ".cshtml"));
    }

    [Fact]
    public void LosCamposDeLosFormulariosTienenLabelAsociado()
    {
        var crear = Leer("Views", "CuentaPorPagar", "Crear_tw.cshtml");
        foreach (var campo in new[] { "NumeroComprobante", "OrdenCompraId", "FechaEmision", "FechaVencimiento", "ImporteNeto", "ImporteIva", "Observaciones" })
        {
            Assert.Contains($"for=\"{campo}\"", crear);
            Assert.Contains($"id=\"{campo}\"", crear);
        }
        // El tipo es un grupo de opciones con su leyenda.
        Assert.Contains("<legend class=\"erp-campo__etiqueta mb-2\">Tipo</legend>", crear);
        Assert.Contains("type=\"radio\" id=\"Tipo-@t\" name=\"Tipo\"", crear);

        var pagar = Leer("Views", "CuentaPorPagar", "Pagar_tw.cshtml");
        foreach (var campo in new[] { "Fecha", "OrigenFondosId", "Referencia", "ChequeId", "Observaciones" })
        {
            Assert.Contains($"for=\"{campo}\"", pagar);
            Assert.Contains($"id=\"{campo}\"", pagar);
        }
        Assert.Contains("<legend class=\"erp-campo__etiqueta mb-2\">Medio</legend>", pagar);
        Assert.Contains("type=\"radio\" id=\"Medio-@m\" name=\"Medio\"", pagar);
        // Cada importe de imputación tiene nombre accesible propio (la tabla es la parcial común).
        Assert.Contains("aria-label=\"@(esPago ? \"Importe a imputar al comprobante\" : \"Importe a aplicar a la factura\") @c.NumeroComprobante\"",
            Leer("Views", "CuentaPorPagar", "_CxpImputacion.cshtml"));
    }

    [Fact]
    public void ElMontoDelPagoNoSeEscribe_EsLaSumaImputadaEnUnCampoOculto()
    {
        // H-02: el importe del pago dejaba de coincidir con lo imputado porque se escribía dos veces. Ahora viaja oculto y lo completa
        // el script con la suma; la regla del servidor (monto = suma imputada) y la idempotencia no cambian.
        var pagar = Leer("Views", "CuentaPorPagar", "Pagar_tw.cshtml");
        Assert.Contains("<input type=\"hidden\" id=\"Monto\" name=\"Monto\"", pagar);
        Assert.Contains("data-cxp-monto-pago", pagar);
        Assert.DoesNotMatch(@"id=""Monto""[^>]*type=""number""", pagar);
        Assert.Contains("name=\"ClaveIdempotencia\"", pagar);
        Assert.Contains("data-prevent-double-submit", pagar);
        Assert.Contains("data-cxp-imputacion", pagar);
        Assert.DoesNotContain("Usar el total imputado", pagar);

        var js = Leer("wwwroot", "js", "cuenta-por-pagar-imputacion.js");
        Assert.Contains("montoPago.value = suma > 0 ? (suma / 100).toFixed(2) : ''", js);
        Assert.Contains("[data-cxp-pagar-saldo]", js);

        var parcial = Leer("Views", "CuentaPorPagar", "_CxpImputacion.cshtml");
        Assert.Contains("data-cxp-pagar-saldo=\"@saldo\"", parcial);
        Assert.Contains("name=\"@(Model.Prefijo)[@i].ComprobanteId\"", parcial);
        Assert.Contains("name=\"@(Model.Prefijo)[@i].Monto\"", parcial);
    }

    [Theory]
    [InlineData("Pagar_tw")]
    [InlineData("AplicarAnticipo_tw")]
    [InlineData("ImputarNotaCredito_tw")]
    public void LasImputacionesUsanLaTablaComun(string vista)
    {
        // H-22: la tabla de imputación estaba triplicada; ahora es la parcial local _CxpImputacion.
        var html = Leer("Views", "CuentaPorPagar", vista + ".cshtml");
        Assert.Contains("<partial name=\"_CxpImputacion\"", html);
        Assert.DoesNotContain("<table", html);
        Assert.Contains("data-erp-errores", html);
        Assert.Contains("<script src=\"~/js/erp-errores.js\"", html);
    }

    [Fact]
    public void ElTotalDelComprobanteEsNetoMasIvaYElServidorLoSigueControlando()
    {
        // D9 A: el total no se escribe; se muestra y viaja oculto. El servidor sigue validando neto + IVA = total.
        var crear = Leer("Views", "CuentaPorPagar", "Crear_tw.cshtml");
        Assert.Contains("<input type=\"hidden\" id=\"ImporteTotal\" name=\"ImporteTotal\"", crear);
        Assert.Contains("data-cxp-total-comprobante-texto", crear);
        Assert.Contains("<script src=\"~/js/cuenta-por-pagar-comprobante.js\"", crear);

        var js = Leer("wwwroot", "js", "cuenta-por-pagar-comprobante.js");
        Assert.Contains("centavos(neto.value) + centavos(iva.value)", js);
    }

    [Fact]
    public void LosErroresDelFormularioSeMuestranTodosJuntos()
    {
        // H-09: antes se mostraba solo el primer error del modelo.
        var controller = Leer("Controllers", "CuentaPorPagarController.cs");
        Assert.DoesNotContain("PrimerError", controller);
        Assert.Contains("ViewBag.Errores = ErroresDelFormulario();", controller);

        var alertas = Leer("Views", "CuentaPorPagar", "_CxpAlertas.cshtml");
        Assert.Contains("ViewBag.Errores as IEnumerable<ErrorFormularioCxp>", alertas);
        Assert.Contains("Html.GenerateIdFromName(e.Campo)", alertas);

        // P-47: el resumen es el común, con el id de siempre.
        Assert.Contains("<partial name=\"_ErroresFormulario\" model=\"@(new ErroresFormularioVista(\"cxp-error\"", alertas);

        var js = Leer("wwwroot", "js", "erp-errores.js");
        Assert.Contains("form[data-erp-errores]", js);
        Assert.Contains("data-erp-resumen-errores", js);
        Assert.DoesNotContain("'role', 'alert'", js);
    }

    [Theory]
    [InlineData("Pagar_tw")]
    [InlineData("Anticipar_tw")]
    public void ElChequeEmitidoSoloSeOfreceConMedioChequeYSinChequesRemiteAReferencia(string vista)
    {
        // H-11 con D1-A: no hay pantalla para cargar cheques emitidos (ChequeController retirado). El bloque solo se ve con
        // medio Cheque (el servidor rechaza un cheque con otro medio) y, sin cheques, una línea dice dónde va el número.
        var html = Leer("Views", "CuentaPorPagar", vista + ".cshtml");

        Assert.Contains("data-cxp-cheque=\"@MedioPagoProveedor.Cheque\" hidden=\"@(d.Medio != MedioPagoProveedor.Cheque)\"", html);
        Assert.Contains("disabled=\"@(d.Medio != MedioPagoProveedor.Cheque)\"", html);
        Assert.Contains("data-cxp-cheque-nota>El número del cheque va en Referencia.</p>", html);
        Assert.DoesNotContain("(solo con medio Cheque)", html);
        Assert.Contains("<script src=\"~/js/cuenta-por-pagar-imputacion.js\"", html);

        var js = Leer("wwwroot", "js", "cuenta-por-pagar-imputacion.js");
        Assert.Contains("querySelectorAll('[data-cxp-cheque]'), iniciarCheque", js);
        Assert.Contains("selector.disabled = !visible", js);
    }

    [Fact]
    public void RegistrarPagoSinOrigenesDeFondosSeBloqueaComoElAnticipo()
    {
        // H-10: el origen es obligatorio en el servidor; sin orígenes activos el formulario no se muestra y se indica el camino.
        var pagar = Leer("Views", "CuentaPorPagar", "Pagar_tw.cshtml");
        var anticipar = Leer("Views", "CuentaPorPagar", "Anticipar_tw.cshtml");

        var bloqueo = pagar.IndexOf("else if (!Model.Origenes.Any())", StringComparison.Ordinal);
        Assert.True(bloqueo > 0, "Pagar_tw.cshtml debe bloquear sin orígenes de fondos.");
        Assert.True(bloqueo < pagar.IndexOf("<form asp-action=\"Pagar\" method=\"post\"", StringComparison.Ordinal),
            "El bloqueo va antes del formulario del pago.");
        foreach (var texto in new[] { "No hay orígenes de fondos activos.", "asp-controller=\"Tesoreria\" asp-action=\"Index\"", "Ir a Tesorería" })
        {
            Assert.Contains(texto, pagar);
            Assert.Contains(texto, anticipar);
        }
    }

    [Theory]
    [InlineData("Index_tw")]
    [InlineData("Detalle_tw")]
    [InlineData("Pagar_tw")]
    [InlineData("Pago_tw")]
    [InlineData("ImputarNotaCredito_tw")]
    [InlineData("EstadoCuenta_tw")]
    [InlineData("Antiguedad_tw")]
    [InlineData("Anticipar_tw")]
    [InlineData("Anticipo_tw")]
    [InlineData("AplicarAnticipo_tw")]
    [InlineData("_CxpImputacion")]
    [InlineData("_CxpResultados")]
    public void LosImportesSeFormateanConElHelperArgentinoYNoConSignoDolarHardcodeado(string vista)
    {
        var html = Leer("Views", "CuentaPorPagar", vista + ".cshtml");

        Assert.DoesNotContain("ToString(\"N2\")", html);
        Assert.DoesNotContain("ToString(\"C2\")", html);
        Assert.DoesNotContain(">$@", html);
        Assert.DoesNotContain("$@", html.Replace("$@\"", "").Replace("$\"", ""));
    }

    [Theory]
    [InlineData(EstadoComprobanteProveedor.Pendiente, TipoComprobanteProveedor.Factura, "Sin pagar")]
    [InlineData(EstadoComprobanteProveedor.ParcialmentePagado, TipoComprobanteProveedor.Factura, "Pago parcial")]
    [InlineData(EstadoComprobanteProveedor.Pagado, TipoComprobanteProveedor.Factura, "Pagada")]
    [InlineData(EstadoComprobanteProveedor.Anulado, TipoComprobanteProveedor.Factura, "Anulada")]
    [InlineData(EstadoComprobanteProveedor.Pendiente, TipoComprobanteProveedor.NotaDebito, "Sin pagar")]
    [InlineData(EstadoComprobanteProveedor.Pagado, TipoComprobanteProveedor.NotaDebito, "Pagada")]
    [InlineData(EstadoComprobanteProveedor.Pendiente, TipoComprobanteProveedor.NotaCredito, "Sin aplicar")]
    [InlineData(EstadoComprobanteProveedor.ParcialmentePagado, TipoComprobanteProveedor.NotaCredito, "Aplicada en parte")]
    [InlineData(EstadoComprobanteProveedor.Pagado, TipoComprobanteProveedor.NotaCredito, "Aplicada")]
    [InlineData(EstadoComprobanteProveedor.Anulado, TipoComprobanteProveedor.NotaCredito, "Anulada")]
    public void ElEstadoDeUnComprobanteSeNombraIgualEnLaInsigniaYEnElFiltro(EstadoComprobanteProveedor estado, TipoComprobanteProveedor tipo, string esperado)
    {
        // P-33 (tanda 2 de Proveedores): la insignia decía «Pendiente» y «Pagado» y el filtro, «Sin pagar» y «Pagados». Ahora los dos
        // dicen «Sin pagar», «Pago parcial», «Pagada» y «Anulada» (se lee «factura»); la nota de crédito se aplica, no se paga.
        Assert.Equal(esperado, TheBuryProject.Helpers.CuentaPorPagarUiHelper.NombreEstado(estado, tipo));
    }

    [Fact]
    public void LosFiltrosDeEstadoUsanLosMismosNombresQueLaInsignia()
    {
        var resultados = Leer("Views", "CuentaPorPagar", "_CxpResultados.cshtml");
        var index = Leer("Views", "CuentaPorPagar", "Index_tw.cshtml");

        Assert.Contains("(\"Pagadas\", EstadoComprobanteProveedor.Pagado, false, false)", resultados);
        Assert.DoesNotContain("\"Pagados\"", resultados);
        Assert.DoesNotContain("Pagado o aplicada", resultados + index);
        Assert.Contains(">Pagada o aplicada</option>", index);
        Assert.Contains(">Anulada</option>", index);
    }

    [Fact]
    public void ElListadoMuestraLeDebesSinDependerDeLaBusqueda_YLaRegionSoloTraeLaCantidad()
    {
        // S-02 (tanda 2 de Proveedores): «Le debés» sale de _LeDebes con la deuda del proveedor elegido (o de todos) y no viaja en la
        // región de la búsqueda en vivo. Antes la región traía el saldo de lo buscado (data-cxp-saldo, data-cxp-filtrado) y el script
        // lo copiaba; ahora solo trae y copia la cantidad.
        var index = Leer("Views", "CuentaPorPagar", "Index_tw.cshtml");
        var resultados = Leer("Views", "CuentaPorPagar", "_CxpResultados.cshtml");
        var js = Leer("wwwroot", "js", "cuenta-por-pagar-listado.js");

        Assert.Contains("<partial name=\"_LeDebes\" model=\"new LeDebesViewModel(deuda, Todos: !f.ProveedorId.HasValue)\" />", index);
        Assert.Contains("<dd data-cxp-resumen-cantidad>@l.Total</dd>", index);
        Assert.Contains("<div id=\"cxp-resultados\" data-cxp-cantidad=\"@l.Total\">", resultados);
        foreach (var viejo in new[] { "data-cxp-saldo", "data-cxp-filtrado", "data-cxp-resumen-saldo", "data-cxp-resumen-nota", "l.SaldoDeuda" })
        {
            Assert.DoesNotContain(viejo, index);
            Assert.DoesNotContain(viejo, resultados);
            Assert.DoesNotContain(viejo, js);
        }
    }

    [Fact]
    public void ElHelperDeUiFormateaEnEsArYNoDependeDeLaCulturaDelProceso()
    {
        var helper = Leer("Helpers", "CuentaPorPagarUiHelper.cs");

        Assert.Contains("CultureInfo.GetCultureInfo(\"es-AR\")", helper);
        Assert.Contains("ToString(\"C2\", Ar)", helper);
    }

    [Theory]
    [InlineData("cuenta-por-pagar-imputacion.js")]
    [InlineData("cuenta-por-pagar-listado.js")]
    [InlineData("erp-errores.js")]
    public void ElScriptSoloAyudaVisualmenteYNoContieneReglasDeNegocio(string archivo)
    {
        var js = Leer("wwwroot", "js", archivo);

        Assert.Contains("NO decide nada", js);
        Assert.DoesNotContain("fetch(", js);
        Assert.DoesNotContain("XMLHttpRequest", js);
        Assert.DoesNotContain("innerHTML", js);
    }

    [Fact]
    public void ElScriptDelComprobanteSoloLee_ElAvisoDeRepetidaYLasOrdenesSonLecturasDelServidor()
    {
        // Tanda 5 (B-3 y A-1): el script del comprobante pide dos lecturas (GET) al servidor, el aviso de número repetido y las órdenes
        // del proveedor elegido; no envía nada ni decide nada: el alta y sus reglas siguen en el servidor.
        var js = Leer("wwwroot", "js", "cuenta-por-pagar-comprobante.js");

        Assert.Contains("NO decide nada", js);
        Assert.Single(Regex.Matches(js, @"fetch\("));
        Assert.Contains("fetch(url, { headers: { Accept: 'application/json' }, signal: control.signal })", js);
        Assert.DoesNotContain("method:", js);
        Assert.DoesNotContain("XMLHttpRequest", js);
        Assert.DoesNotContain("innerHTML", js);

        var controller = Leer("Controllers", "CuentaPorPagarController.cs");
        foreach (var accion in new[] { "ComprobantesParecidos", "OrdenesDelProveedor" })
            Assert.Matches($@"\[HttpGet\]\s+\[PermisoRequerido\(Modulo = ""cuentasporpagar"", Accion = ""createinvoice""\)\]\s+public async Task<IActionResult> {accion}\(", controller);
    }

    [Fact]
    public void ElComprobanteNoTienePasoPrevio_ElProveedorSeEligeEnElBuscadorYLaNotaDeCreditoNoPideVencimientoNiOrden()
    {
        // A-1 (tanda 5): el paso «¿De qué proveedor?» con su «Continuar» no existe más; el proveedor se elige en el buscador común.
        var crear = Leer("Views", "CuentaPorPagar", "Crear_tw.cshtml");
        Assert.DoesNotContain("Continuar", crear);
        Assert.DoesNotContain("method=\"get\"", crear);
        Assert.Contains("<partial name=\"_BuscadorProveedor\" model=\"@(new BuscadorProveedorVista(\"ProveedorId\", \"ProveedorId\", proveedor?.Id, proveedor?.Nombre))\" />", crear);

        // S-10 a: el orden del papel, con los plazos desde la emisión; el vencimiento no tiene tope y la emisión, el de siempre (B-4).
        foreach (var (antes, despues) in new[] { ("name=\"Tipo\"", "id=\"NumeroComprobante\""), ("id=\"NumeroComprobante\"", "id=\"FechaEmision\""),
                     ("id=\"FechaEmision\"", "id=\"FechaVencimiento\""), ("id=\"FechaVencimiento\"", "id=\"ImporteNeto\""),
                     ("id=\"ImporteNeto\"", "id=\"ImporteIva\""), ("id=\"ImporteIva\"", "id=\"Observaciones\"") })
            Assert.True(crear.IndexOf(antes, StringComparison.Ordinal) < crear.IndexOf(despues, StringComparison.Ordinal), $"{antes} va antes que {despues}");
        foreach (var dias in new[] { "0", "30", "60" })
            Assert.Contains($"data-cxp-plazo=\"{dias}\"", crear);
        Assert.Contains("max=\"@Reloj.HoyIso(1)\"", crear);
        Assert.DoesNotMatch(@"id=""FechaVencimiento""[^>]*max=", crear);

        // Con nota de crédito, el vencimiento y la orden se ocultan y no se envían (campos deshabilitados).
        Assert.Equal(2, Regex.Matches(crear, @"data-cxp-sin-nota-credito hidden=""@esNotaCredito""").Count);
        Assert.Contains("<select id=\"OrdenCompraId\" name=\"OrdenCompraId\" class=\"select-erp\" disabled=\"@esNotaCredito\"", crear);
        var js = Leer("wwwroot", "js", "cuenta-por-pagar-comprobante.js");
        Assert.Contains("[data-cxp-sin-nota-credito]", js);

        // S-05: desde una orden, el panel; nunca completa los importes solo (D-03).
        var panel = Leer("Views", "CuentaPorPagar", "_CxpComprobanteOrden.cshtml");
        Assert.Contains("data-cxp-usar-orden", panel);
        Assert.Contains("data-cxp-comparacion", panel);
        Assert.Contains("data-cxp-sin-nota-credito hidden=\"@esNotaCredito\"", panel);
        Assert.DoesNotContain("<form", panel);
    }

    [Fact]
    public void ElDetalleTieneLasAccionesArriba_YSoloDibujaLasSeccionesConAlgo()
    {
        // Tanda 5 (S-10 c): Pagar o Usar en facturas y «Más» en el encabezado, antes de los datos; Anular sigue siendo _CxpAnular.
        var detalle = Leer("Views", "CuentaPorPagar", "Detalle_tw.cshtml");
        var datos = detalle.IndexOf("<dl class=\"erp-datos\">", StringComparison.Ordinal);
        foreach (var accion in new[] { "asp-action=\"Pagar\" asp-route-proveedorId=\"@c.ProveedorId\" asp-route-comprobanteId=\"@c.Id\" asp-route-returnUrl=\"@aca\"",
                     "asp-action=\"ImputarNotaCredito\" asp-route-id=\"@c.Id\" asp-route-returnUrl=\"@aca\"", "popovertarget=\"cxp-detalle-mas\"",
                     "href=\"#cxp-anular\"" })
            Assert.InRange(detalle.IndexOf(accion, StringComparison.Ordinal), 0, datos);
        Assert.Contains("<partial name=\"_CxpAnular\" model='new AnulacionCxpViewModel(\"Anular\", c.Id, \"Anular comprobante\"", detalle);
        Assert.Contains("@if (!esNc && Model.Pagos.Any())", detalle);
        Assert.Contains("@if (!esNc && Model.Anticipos.Any())", detalle);
        Assert.Contains("@if (Model.NotasCredito.Any())", detalle);
        Assert.Contains("Pago n.º @p.PagoId del @CuentaPorPagarUiHelper.Fecha(p.FechaPago)", detalle);
        Assert.Contains("User.TienePermiso(\"proveedores\", \"view\")", detalle);
    }

    [Theory]
    [InlineData("Pagar_tw")]
    [InlineData("Anticipar_tw")]
    [InlineData("AplicarAnticipo_tw")]
    [InlineData("ImputarNotaCredito_tw")]
    public void LosFormulariosDeDineroNoRestauranLosImportesYAvisanLoRegistradoHacePoco(string vista)
    {
        // B-1 (P-40): al volver con «Atrás» el navegador no repone lo escrito (la clave de idempotencia ya es otra) y la pantalla
        // avisa, sin bloquear, lo registrado hace poco. El aviso es un estado (role="status"), no un error.
        var html = Leer("Views", "CuentaPorPagar", vista + ".cshtml");
        var form = Regex.Matches(html, @"<form\b[^>]*>").Select(m => m.Value).Single(f => f.Contains("method=\"post\"", StringComparison.Ordinal));
        Assert.Contains("autocomplete=\"off\"", form);
        Assert.Contains("data-prevent-double-submit", form);
        Assert.Contains("<div id=\"cxp-reciente\" class=\"alert-erp alert-erp-warning\" role=\"status\" data-cxp-reciente>", html);
        Assert.True(html.IndexOf("data-cxp-reciente", StringComparison.Ordinal) < html.IndexOf(form, StringComparison.Ordinal),
            "el aviso va antes del formulario");
    }

    [Fact]
    public void LosImportesUsanLaReglaDeMontosConElTopeDelServidor_YLosTotalesNoMuestranUnNumeroFalso()
    {
        // B-12: el tope del navegador sale de la constante del servidor, nunca escrito a mano en la vista.
        foreach (var (vista, campos) in new[]
                 {
                     ("_CxpImputacion", 1), ("Anticipar_tw", 1), ("Crear_tw", 2)
                 })
        {
            var html = Leer("Views", "CuentaPorPagar", vista + ".cshtml");
            Assert.Equal(campos, Regex.Matches(html, "data-rule=\"monto\" data-monto-max=\"@CuentaPorPagarImportesUi.Maximo\"").Count);
            Assert.DoesNotContain("9999999999999", html);
        }

        // P-17: mientras un importe esté ambiguo o sin corregir, el total es «—» (lo sabe input-rules.js).
        foreach (var archivo in new[] { "cuenta-por-pagar-imputacion.js", "cuenta-por-pagar-comprobante.js" })
        {
            var js = Leer("wwwroot", "js", archivo);
            Assert.Contains("typeof window.montoSinCorregir === 'function' && !!window.montoSinCorregir(campo)", js);
            Assert.Contains("'—'", js);
        }
    }

    [Fact]
    public void ElMenuLateralYLosEnlacesExigenElPermisoCorrespondiente()
    {
        // El menú y las pestañas salen de NavegacionModulos (los permisos por entrada: NavegacionModulosTests).
        Assert.Contains("NavegacionModulos.Menu(User", Leer("Views", "Shared", "_Layout.cshtml"));
        Assert.Contains("Permiso(\"cuentasporpagar\", \"view\")", Leer("Helpers", "NavegacionModulos.cs"));

        var proveedor = Leer("Views", "Shared", "_ProveedorContexto.cshtml");
        Assert.Contains("User.TienePermiso(\"cuentasporpagar\", \"view\")", proveedor);

        // «Registrar factura» en la ficha de la orden: la ofrece OrdenCompraAccionesUi, el cálculo único de las acciones de una orden,
        // con el permiso de cargar comprobantes y el de ver Cuentas por pagar, como el servidor (qué se ofrece en cada estado:
        // OrdenCompraUiContractTests).
        var orden = Leer("Views", "OrdenCompra", "Details_tw.cshtml");
        Assert.Contains("PermisosOrdenCompraUi.De(User)", orden);
        Assert.Contains("RegistrarFactura: user.TienePermiso(\"cuentasporpagar\", \"view\") && user.TienePermiso(\"cuentasporpagar\", \"createinvoice\")",
            Leer("Helpers", "OrdenCompraUiHelper.cs"));
    }

    [Fact]
    public void LaMigracionAddCuentasPorPagarSoloCreaLoNuevo()
    {
        var carpeta = Path.Combine(FindRepoRoot(), "Migrations");
        var archivo = Directory.GetFiles(carpeta, "*_AddCuentasPorPagar.cs").Single();
        var codigo = File.ReadAllText(archivo);

        Assert.Equal(4, Regex.Matches(codigo, @"migrationBuilder\.CreateTable\(").Count);
        foreach (var tabla in new[] { "ComprobantesProveedor", "PagosProveedor", "PagoProveedorImputaciones", "ImputacionesNotaCredito" })
            Assert.Contains($"name: \"{tabla}\"", codigo);
        Assert.DoesNotContain("AddColumn", codigo);
        Assert.DoesNotContain("AlterColumn", codigo);
        Assert.DoesNotContain("DropColumn", codigo);
        Assert.DoesNotContain("DropIndex", codigo);
        Assert.DoesNotContain("DeleteData", codigo);
        Assert.DoesNotContain("InsertData", codigo);
        Assert.DoesNotContain("onDelete: ReferentialAction.Cascade", codigo);
        Assert.Contains("onDelete: ReferentialAction.Restrict", codigo);
    }

    [Fact]
    public void ElListadoTieneElFormatoDeClientes_PestanasEnLaTarjetaBusquedaEnVivoYConteoConFiltrosQueSeQuitan()
    {
        // Pedido del propietario (2026-12-31): las tablas de Proveedores siguen el formato de la de Clientes.
        var index = Leer("Views", "CuentaPorPagar", "Index_tw.cshtml");
        var resultados = Leer("Views", "CuentaPorPagar", "_CxpResultados.cshtml");
        var controller = Leer("Controllers", "CuentaPorPagarController.cs");

        // Las pestañas del módulo, dentro de la tarjeta del listado (no en la barra del layout), y el resumen en la misma tarjeta.
        Assert.Contains("ViewData[\"SinBarraModulo\"] = true;", index);
        Assert.Contains("NavegacionModulos.Barra(User, \"CuentaPorPagar\", \"Index\")", index);
        Assert.Contains("<div class=\"modulo-cabeza erp-listado__cabeza\">", index);
        var cabeza = index.IndexOf("<div class=\"modulo-cabeza erp-listado__cabeza\">", StringComparison.Ordinal);
        var resumen = index.IndexOf("<dl class=\"erp-datos min-w-0 flex-1\" data-cxp-resumen-listado>", StringComparison.Ordinal);
        var busqueda = index.IndexOf("<div class=\"erp-listado__barra erp-listado__barra--busqueda\">", StringComparison.Ordinal);
        Assert.True(cabeza > 0 && cabeza < resumen && resumen < busqueda, "El resumen va dentro de la tarjeta, entre las pestañas y la búsqueda.");

        // Búsqueda en vivo: la lupa adentro, sin «Buscar», y la región que se vuelve a pedir con ?parcial=true.
        Assert.Contains("data-listado=\"cxp-resultados\"", index);
        Assert.Contains("<div class=\"erp-listado__campo\">", index);
        Assert.DoesNotMatch(@"\sBuscar\s*</button>", index);
        Assert.Contains("<span class=\"erp-listado__texto-largo\">Más filtros</span><span class=\"erp-listado__texto-corto\">Filtros</span>", index);
        Assert.Contains("<script src=\"~/js/erp-listado.js\"", index);
        Assert.Contains("<script src=\"~/js/cuenta-por-pagar-listado.js\"", index);
        Assert.Contains("<partial name=\"_CxpResultados\"", index);
        Assert.Contains("<div id=\"cxp-resultados\"", resultados);
        Assert.Contains("Index(FiltroComprobantesProveedor filtro, bool parcial = false)", controller);
        // Tanda 2 de Proveedores (S-02): con parcial, solo la región, como antes; sin parcial, además «Le debés», que la región no trae.
        var codigoIndex = controller.Replace("\r\n", "\n");
        Assert.Contains("if (parcial)\n                return PartialView(\"_CxpResultados\", vm);", codigoIndex);
        Assert.Contains("vm.Deuda = await _service.ObtenerDeudaAsync(filtro.ProveedorId);\n            return View(\"Index_tw\", vm);", codigoIndex);

        // El conteo siempre a la vista, con un botón por cada filtro aplicado que lo quita.
        Assert.Contains("<p id=\"cxp-conteo\" class=\"erp-listado__aplicados erp-listado__conteo\" role=\"status\">", resultados);
        foreach (var filtro in new[] { "Busqueda", "ProveedorId", "Tipo", "Estado", "SoloPorPagar", "SoloVencidos", "VencimientoDesde", "VencimientoHasta" })
            Assert.Contains($"<a href=\"@Enlace((\"{filtro}\", null))\" class=\"erp-listado__quitar\"", resultados);
        // El servicio no ordena por columna: no hay encabezados que ordenan.
        Assert.DoesNotContain("erp-listado__orden", resultados);
    }

    [Theory]
    [InlineData("Detalle_tw", 3)]
    [InlineData("EstadoCuenta_tw", 3)]
    [InlineData("Antiguedad_tw", 1)]
    [InlineData("Pago_tw", 1)]
    [InlineData("Anticipo_tw", 1)]
    [InlineData("_CxpImputacion", 1)]
    [InlineData("_CxpResultados", 1)]
    public void LasTablasTienenElFormatoDeClientes_DeBordeABordeConTituloYTarjetaPropia(string vista, int tablas)
    {
        var html = Leer("Views", "CuentaPorPagar", vista + ".cshtml");

        Assert.Equal(tablas, Regex.Matches(html, "<table ").Count);
        Assert.Equal(tablas, Regex.Matches(html, @"<table class=""erp-tabla erp-listado__tabla cxp-tabla"" data-erp-cards>\s*<caption class=""sr-only"">").Count);
        Assert.Equal(tablas, Regex.Matches(html, @"<div class=""(mt-3 )?erp-listado__region"" role=""region"" aria-label=""[^""]+""( aria-describedby=""cxp-conteo"")? tabindex=""0"">").Count);
        Assert.DoesNotContain("overflow-x-auto", html);
        Assert.DoesNotContain("data-card=\"title\"", html);
        Assert.DoesNotContain("data-card=\"half\"", html);
        // La primera columna no es un enlace subrayado: abre la fila (erp-listado__numero) o la nombra (erp-listado__cliente).
        var cuerpo = html[html.IndexOf("<tbody>", StringComparison.Ordinal)..];
        Assert.DoesNotContain("class=\"erp-enlace", cuerpo);
        // Entre 640 y 1280 px erp-listado.css esconde la columna «fecha»: solo el listado la usa, con la copia debajo del número.
        if (vista != "_CxpResultados") Assert.DoesNotContain("data-col=\"fecha\"", html);
        // La columna de acciones es el pie de la tarjeta (erp-table-cards.js no lee el texto .sr-only).
        Assert.Equal(Regex.Matches(html, "<span class=\"sr-only\">Acciones</span>").Count,
            Regex.Matches(html, "<th scope=\"col\" data-card=\"actions\"><span class=\"sr-only\">Acciones</span></th>").Count);
    }

    [Fact]
    public void LaTablaDeImputacionTieneCampos_NoCubreLaFilaConUnEnlace()
    {
        // Con campos en la fila, erp-listado__numero (su ::after cubre la fila) taparía los importes y las casillas.
        var html = Leer("Views", "CuentaPorPagar", "_CxpImputacion.cshtml");
        Assert.DoesNotMatch(@"class=""[^""]*erp-listado__numero", html);
        Assert.Contains("<span class=\"erp-listado__cliente whitespace-nowrap\">@c.NumeroComprobante</span>", html);
    }

    [Theory]
    [InlineData("Index_tw")]
    [InlineData("Detalle_tw")]
    [InlineData("EstadoCuenta_tw")]
    [InlineData("Antiguedad_tw")]
    [InlineData("Pago_tw")]
    [InlineData("Anticipo_tw")]
    [InlineData("Pagar_tw")]
    [InlineData("AplicarAnticipo_tw")]
    [InlineData("ImputarNotaCredito_tw")]
    public void LasPantallasConTablasCarganElCssDelListadoYElDelModulo(string vista)
    {
        var html = Leer("Views", "CuentaPorPagar", vista + ".cshtml");
        Assert.Contains("<link rel=\"stylesheet\" href=\"~/css/erp-listado.css\" asp-append-version=\"true\" />", html);
        Assert.Contains("<link rel=\"stylesheet\" href=\"~/css/cuentaporpagar.css\" asp-append-version=\"true\" />", html);
    }

    /// <summary>
    /// La vista y, si las usa, la tabla de imputación común (_CxpImputacion) y la región de resultados del listado (_CxpResultados),
    /// que es donde viven sus tablas.
    /// </summary>
    private static string ConParciales(string vista)
    {
        var html = Leer("Views", "CuentaPorPagar", vista + ".cshtml");
        foreach (var parcial in new[] { "_CxpImputacion", "_CxpResultados" })
        {
            if (html.Contains($"<partial name=\"{parcial}\"", StringComparison.Ordinal))
                html += Leer("Views", "CuentaPorPagar", parcial + ".cshtml");
        }
        return html;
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

        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
    }
}
