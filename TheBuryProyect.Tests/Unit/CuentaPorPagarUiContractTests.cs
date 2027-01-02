using System.Text.RegularExpressions;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;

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

        // Tanda 7: la clase es partial (la cuenta corriente, el pago y el adelanto, en CuentaPorPagarController.CuentaCorriente.cs); los
        // atributos de la clase están en este archivo y valen para las dos partes.
        Assert.Contains("[PermisoRequerido(Modulo = \"cuentasporpagar\", Accion = \"view\")]\n    public partial class CuentaPorPagarController", codigo);
        Assert.DoesNotContain("PermisoRequerido(Modulo = \"cuentasporpagar\", Accion = \"view\")", Leer("Controllers", "CuentaPorPagarController.CuentaCorriente.cs"));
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
        var codigo = Leer("Controllers", "CuentaPorPagarController.cs") + Leer("Controllers", "CuentaPorPagarController.CuentaCorriente.cs");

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
        var html = ConParciales(vista);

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
            Assert.Contains("data-cxp-vacio", ConParciales(vista));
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

        // «Cómo pagás» es la columna común del pago y del adelanto (_PagoComoPagas).
        var pagar = ConParciales("Pagar_tw");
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
        // H-22: la tabla de imputación estaba triplicada; ahora es la parcial local _CxpImputacion (en «Usar saldo a favor», dentro de
        // la pantalla común _UsarSaldoAFavor).
        var html = ConParciales(vista, "_CxpImputacion");
        Assert.Contains("<partial name=\"_CxpImputacion\"", html);
        Assert.DoesNotContain("<table", html);
        Assert.Contains("data-erp-errores", html);
        Assert.Contains("<script src=\"~/js/erp-errores.js\"", Leer("Views", "CuentaPorPagar", vista + ".cshtml"));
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
        // medio Cheque (el servidor rechaza un cheque con otro medio) y, sin cheques, una línea dice dónde va el número. El bloque está
        // en la columna «Cómo pagás», común a los dos modos (_PagoComoPagas).
        var html = ConParciales(vista);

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
        Assert.True(bloqueo > 0, "Pagar_tw.cshtml debe bloquear sin cuentas de pago.");
        Assert.True(bloqueo < pagar.IndexOf("<form asp-action=\"Pagar\" method=\"post\"", StringComparison.Ordinal),
            "El bloqueo va antes del formulario del pago.");
        // Crear la primera cuenta vuelve a la pantalla por GET (recargar reenviaría un POST rechazado).
        Assert.Contains("Volver = Url.Action(\"Pagar\", new { proveedorId = Model.Proveedor.Id", pagar);
        Assert.Contains("Volver = Url.Action(\"Anticipar\", new { proveedorId = Model.Proveedor.Id", anticipar);
        foreach (var texto in new[] { "No hay cuentas de pago activas.", "asp-controller=\"Tesoreria\" asp-action=\"Index\" asp-route-cuentas=\"lista\"", "Ir a las cuentas de pago" })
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
    [InlineData("_PagoEncabezado")]
    [InlineData("_PagoComoPagas")]
    [InlineData("_UsarSaldoAFavor")]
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
        Assert.Contains("@CuentaPorPagarUiHelper.NumeroPago(p.PagoId) del @CuentaPorPagarUiHelper.Fecha(p.FechaPago)", detalle);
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
        var html = ConParciales(vista);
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
        // Tanda 7 (S-09): las pestañas y las vistas de «Facturas y pagos», con el parcial que comparten las tres vistas.
        Assert.Contains("<div class=\"modulo-cabeza erp-listado__cabeza\">", Leer("Views", "CuentaPorPagar", "_FacturasYPagosPestanas.cshtml"));
        var cabeza = index.IndexOf("<partial name=\"_FacturasYPagosPestanas\" model=\"barra\" />", StringComparison.Ordinal);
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
        foreach (var filtro in new[] { "Busqueda", "ProveedorId", "Tipo", "Estado", "SoloPorPagar", "SoloVencidos", "SoloNotasCreditoSinUsar", "VencimientoDesde", "VencimientoHasta" })
            Assert.Contains($"<a href=\"@Enlace((\"{filtro}\", null))\" class=\"erp-listado__quitar\"", resultados);
        // El servicio no ordena por la columna que se elige: no hay encabezados que ordenan. Tanda 7: el orden lo fija el filtro (lo que
        // falta pagar, por vencimiento; lo demás, por emisión) y lo dicen aria-sort en esa columna y el conteo.
        Assert.DoesNotContain("erp-listado__orden", resultados);
        Assert.Contains("<th scope=\"col\" data-col=\"fecha\" aria-sort=\"@(l.PorVencimiento ? null : \"descending\")\">Emisión</th>", resultados);
        Assert.Contains("<th scope=\"col\" data-col=\"vence\" aria-sort=\"@(l.PorVencimiento ? \"ascending\" : null)\">Vencimiento</th>", resultados);
        Assert.Contains("<span data-cxp-orden>", resultados);
    }

    [Fact]
    public void ElListadoDeFacturas_BuscaPorNumeroOProveedor_CuentaCadaFiltroRapido_YLaFilaLlevaAlProveedor()
    {
        // Tanda 7 de Proveedores (S-09, P-21, P-33, CXP-05): «Facturas», la vista de «Facturas y pagos».
        var index = Leer("Views", "CuentaPorPagar", "Index_tw.cshtml");
        var resultados = Leer("Views", "CuentaPorPagar", "_CxpResultados.cshtml");
        var controller = Leer("Controllers", "CuentaPorPagarController.cs");

        Assert.Contains("ViewData[\"Title\"] = \"Facturas\";", index);
        Assert.Contains("<h1 class=\"sr-only\">Facturas</h1>", index);
        // La búsqueda dice qué encuentra: el número o el proveedor, por razón social o nombre de fantasía.
        Assert.Contains("<label class=\"sr-only\" for=\"f-busqueda\">Buscar por número de comprobante o por proveedor (razón social o nombre de fantasía)</label>", index);
        Assert.Contains("placeholder=\"Número o proveedor\"", index);
        // «Por proveedor» es una vista (sub-pestaña): el listado ya no tiene el botón «Antigüedad de deuda».
        Assert.DoesNotContain("asp-action=\"Antiguedad\"", index);
        // «Adelantar dinero», en «Más» junto a «Registrar pago», con el mismo permiso y la vuelta a este lugar.
        var pagar = index.IndexOf("Registrar pago", StringComparison.Ordinal);
        var adelantar = index.IndexOf("<a asp-action=\"Anticipar\" asp-route-proveedorId=\"@f.ProveedorId\" asp-route-returnUrl=\"@aca\" data-cxp-vuelta class=\"erp-menu__item\">", StringComparison.Ordinal);
        Assert.True(pagar > 0 && adelantar > pagar, "«Adelantar dinero» va en el «Más» de «Registrar pago».");
        Assert.True(index.LastIndexOf("@if (Model.PuedeRegistrarPagos)", adelantar, StringComparison.Ordinal) > 0);
        // «Notas de crédito sin usar» en «Más filtros»; «Sin pagar» y «Pago parcial» siguen, por separado, en el estado (Q-42).
        Assert.Contains("<input type=\"checkbox\" name=\"SoloNotasCreditoSinUsar\" value=\"true\" checked=\"@f.SoloNotasCreditoSinUsar\" />", index);
        Assert.Contains(">Sin pagar</option>", index);
        Assert.Contains(">Pago parcial</option>", index);

        // Los filtros rápidos: las dos colas de trabajo con su cantidad contada en el servidor, «Pagadas» y «Todas».
        var rapidos = new[] { "(\"Por pagar\", null, false, true)", "(\"Vencidas\", null, true, false)", "(\"Pagadas\", EstadoComprobanteProveedor.Pagado, false, false)", "(\"Todas\", null, false, false)" };
        var posiciones = rapidos.Select(r => resultados.IndexOf(r, StringComparison.Ordinal)).ToArray();
        Assert.All(posiciones, p => Assert.True(p > 0));
        Assert.Equal(posiciones.OrderBy(p => p), posiciones);
        Assert.DoesNotContain("(\"Sin pagar\", EstadoComprobanteProveedor.Pendiente", resultados);
        Assert.Contains("@r.Texto <span class=\"erp-filtros-rapidos__cantidad\">@l.Conteos.PorPagar.ToString(\"N0\")</span></a>", resultados);
        Assert.Contains("@r.Texto <span class=\"erp-filtros-rapidos__cantidad\">@l.Conteos.Vencidas.ToString(\"N0\")</span></a>", resultados);

        // El proveedor abre su ficha solo con proveedores.view, decidido en el servidor; el enlace queda por encima del que cubre la fila.
        Assert.Contains("PuedeVerProveedores = User.TienePermiso(\"proveedores\", \"view\")", controller);
        Assert.Contains("class=\"erp-enlace erp-listado__cliente cxp-listado__proveedor\" data-cxp-proveedor>@c.ProveedorNombre</a>", resultados);
        Assert.Contains("a.cxp-listado__proveedor {", Leer("wwwroot", "css", "cuentaporpagar.css"));
        // «Más» de la fila: ver el comprobante (si «Pagar» está a la vista), la cuenta corriente y la ficha del proveedor.
        foreach (var opcion in new[] { "Ver el comprobante", "Cuenta corriente del proveedor", "Ficha del proveedor" })
            Assert.Contains(opcion, resultados);
    }

    [Fact]
    public void PorProveedor_EsUnaVistaDeFacturasYPagos_ConLeDebesYLoQueEstaAFavorEnSuColumna()
    {
        // Tanda 7 de Proveedores (S-09): la antigüedad es «Por proveedor», con las pestañas en su tarjeta y el formato de Clientes.
        var vista = Leer("Views", "CuentaPorPagar", "Antiguedad_tw.cshtml");

        Assert.Contains("ViewData[\"Title\"] = \"Por proveedor\";", vista);
        Assert.Contains("ViewData[\"SinBarraModulo\"] = true;", vista);
        Assert.Contains("NavegacionModulos.Barra(User, \"CuentaPorPagar\", \"Antiguedad\")", vista);
        var cabeza = vista.IndexOf("<partial name=\"_FacturasYPagosPestanas\" model=\"barra\" />", StringComparison.Ordinal);
        var resumen = vista.IndexOf("<dl class=\"erp-datos min-w-0 flex-1\" data-cxp-ant-deuda>", StringComparison.Ordinal);
        var tabla = vista.IndexOf("<table ", StringComparison.Ordinal);
        Assert.True(cabeza > 0 && cabeza < resumen && resumen < tabla, "Las pestañas van primero en la tarjeta, después «Le debés» y la tabla.");
        Assert.Contains("<partial name=\"_LeDebes\" model=\"new LeDebesViewModel(Model.Deuda, Todos: !Model.ProveedorId.HasValue)\" />", vista);
        Assert.DoesNotContain("A favor sin aplicar", vista);
        Assert.Contains(">A favor sin usar</th>", vista);
        // Cada fila lleva a la cuenta corriente del proveedor, con la vuelta a este lugar; lo vencido hace más de 60 días, también con texto.
        Assert.Contains("<a asp-action=\"EstadoCuenta\" asp-route-proveedorId=\"@p.ProveedorId\" asp-route-returnUrl=\"@aca\"", vista);
        Assert.Contains("Tiene deuda vencida hace más de 60 días", vista);
        // Sin miga ni título propio: el título lo da la vista elegida en las pestañas.
        Assert.DoesNotContain("Ruta de navegación", vista);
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
        // La primera columna no es un enlace subrayado: abre la fila (erp-listado__numero) o la nombra (erp-listado__cliente). Tanda 7:
        // otra columna sí puede llevar un enlace propio, por encima del de la fila (el proveedor del listado abre su ficha).
        var cuerpo = html[html.IndexOf("<tbody>", StringComparison.Ordinal)..];
        foreach (Match primera in Regex.Matches(cuerpo, @"<td data-col=""numero"">.*?</td>", RegexOptions.Singleline))
            Assert.DoesNotContain("class=\"erp-enlace", primera.Value);
        foreach (Match enlace in Regex.Matches(cuerpo, @"class=""erp-enlace[^""]*"""))
            Assert.Contains("cxp-listado__proveedor", enlace.Value);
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

    [Fact]
    public void PagarYAdelantarSonDosModosDeLaMismaPantalla_CadaUnoConSuEnvioYSuClave()
    {
        // Tanda 3 de Proveedores (CXP-16): «Pagar facturas» (Pagar) y «Adelantar dinero» (Anticipar) comparten el encabezado con los dos
        // modos y la columna «Cómo pagás»; cada uno sigue enviando a su acción con su propia ClaveIdempotencia.
        var encabezado = Leer("Views", "CuentaPorPagar", "_PagoEncabezado.cshtml");
        Assert.Contains("<nav class=\"modulo-subtabs cxp-modos mt-3\" aria-label=\"Qué registrás\" data-cxp-modos>", encabezado);
        Assert.Contains("aria-current=\"@(Model.EsAdelanto ? null : \"page\")\">Pagar facturas</a>", encabezado);
        Assert.Contains("aria-current=\"@(Model.EsAdelanto ? \"page\" : null)\">Adelantar dinero</a>", encabezado);
        Assert.Equal(2, Regex.Matches(encabezado, "asp-route-proveedorId=\"@p\\?\\.Id\" asp-route-returnUrl=\"@vuelta\\?\\.Url\"").Count);
        Assert.DoesNotContain("data-modulo-tabs", encabezado);

        foreach (var (vista, accion) in new[] { ("Pagar_tw", "Pagar"), ("Anticipar_tw", "Anticipar") })
        {
            var html = Leer("Views", "CuentaPorPagar", vista + ".cshtml");
            Assert.Contains("<partial name=\"_PagoEncabezado\" model=\"Model\" />", html);
            Assert.Contains("<partial name=\"_PagoElegirProveedor\" model=\"Model\" />", html);
            Assert.Contains("<partial name=\"_PagoComoPagas\" model=\"Model.ComoPagas()\" />", html);
            Assert.Contains($"<form asp-action=\"{accion}\" method=\"post\" autocomplete=\"off\" data-prevent-double-submit", html);
            Assert.Contains("<input type=\"hidden\" name=\"ClaveIdempotencia\" value=\"@d.ClaveIdempotencia\" />", html);
            Assert.Contains("<span data-cxp-submit-importe=\" de \">", html);
        }
    }

    [Fact]
    public void SinProveedorSeBuscaEnLugarDeElegirDeUnaListaConTodos()
    {
        // S-04: el buscador común (Shared/_BuscadorProveedor), solo con proveedores activos, y «Continuar» (no navega al elegir).
        var elegir = Leer("Views", "CuentaPorPagar", "_PagoElegirProveedor.cshtml");
        Assert.Contains("Html.PartialAsync(\"_BuscadorProveedor\", new BuscadorProveedorVista(Id: \"proveedorId\", Name: \"proveedorId\"", elegir);
        Assert.Contains("SoloActivos: true", elegir);
        Assert.Contains("method=\"get\"", elegir);
        Assert.Contains(">Continuar</button>", elegir);
        foreach (var vista in new[] { "Pagar_tw", "Anticipar_tw", "_PagoElegirProveedor" })
            Assert.DoesNotContain("<select id=\"proveedorId\"", Leer("Views", "CuentaPorPagar", vista + ".cshtml"));
        Assert.DoesNotContain("ObtenerProveedoresAsync", Regex.Match(Leer("Controllers", "CuentaPorPagarController.cs"),
            @"private async Task<PagoProveedorFormViewModel> ArmarFormularioPagoAsync[\s\S]*?// S-10\(b\)").Value);
    }

    [Fact]
    public void ComoPagas_FechaHastaMananaAvisoDeEfectivoYCrearOtraCuenta()
    {
        var como = Leer("Views", "CuentaPorPagar", "_PagoComoPagas.cshtml");
        // B-4: la fecha no puede pasar de mañana (día comercial).
        Assert.Contains("max=\"@Reloj.HoyIso(1)\"", como);
        // B-7: con «Efectivo», la línea que dice que no sale de la Caja de ventas; la muestra el CSS (:has), sin script.
        Assert.Contains("<p id=\"cxp-pago-efectivo\" class=\"erp-campo__ayuda cxp-aviso-efectivo\" data-cxp-aviso-efectivo>@avisoEfectivo</p>", como);
        Assert.Contains("\"Este adelanto no sale de la Caja de ventas.\" : \"Este pago no sale de la Caja de ventas.\"", como);
        Assert.Contains(".cxp-medio:has(input[name=\"Medio\"][value=\"Efectivo\"]:checked) .cxp-aviso-efectivo", Leer("wwwroot", "css", "cuentaporpagar.css"));
        // S-03: el origen lo ordena y rotula el helper; debajo, «+ Crear otra cuenta» para este select.
        Assert.Contains("<option value=\"@o.Id\" selected=\"@o.Elegida\">@o.Texto</option>", como);
        Assert.Contains("<partial name=\"~/Views/Tesoreria/_NuevoOrigenDialogo.cshtml\" model='new NuevoOrigenDialogoVista(\"OrigenFondosId\")' />", como);
        // CXP-12: sin cuentas activas, el mismo diálogo con «Crear una cuenta» como acción principal, que vuelve a la pantalla por GET.
        foreach (var vista in new[] { "Pagar_tw", "Anticipar_tw" })
            Assert.Contains("<partial name=\"~/Views/Tesoreria/_NuevoOrigenDialogo.cshtml\" model='new NuevoOrigenDialogoVista(\"OrigenFondosId\") { SinCuentas = true, Volver = Url.Action(",
                Leer("Views", "CuentaPorPagar", vista + ".cshtml"));
    }

    [Fact]
    public void ElSaldoAFavorSeUsaEnUnaSolaPantalla_YVuelveAlLugarDeOrigen()
    {
        // S-10(b): la nota de crédito y el adelanto usan la misma pantalla; cada una envía a su acción de siempre.
        foreach (var (vista, fabrica) in new[] { ("AplicarAnticipo_tw", "DeAnticipo"), ("ImputarNotaCredito_tw", "DeNotaCredito") })
        {
            var html = Leer("Views", "CuentaPorPagar", vista + ".cshtml");
            Assert.Contains($"var vista = UsarSaldoAFavorVista.{fabrica}(Model);", html);
            Assert.Contains("<partial name=\"_UsarSaldoAFavor\" model=\"vista\" />", html);
            Assert.DoesNotContain("<form", html);
        }
        var usar = Leer("Views", "CuentaPorPagar", "_UsarSaldoAFavor.cshtml");
        Assert.Contains("<form asp-action=\"@Model.Accion\" asp-route-id=\"@Model.Id\" method=\"post\" autocomplete=\"off\"", usar);
        Assert.Contains("<input type=\"hidden\" name=\"claveIdempotencia\" value=\"@Model.ClaveIdempotencia\" />", usar);
        Assert.Contains("Usar<span data-cxp-submit-importe=\" \">", usar);
        Assert.Contains("<span class=\"erp-total__etiqueta\">Usás</span>", usar);

        // Al guardar, a la vuelta si es local (el pago, con los saldos nuevos); si no, como siempre.
        var controller = Leer("Controllers", "CuentaPorPagarController.cs");
        Assert.Contains("return this.VolverO(returnUrl, RedirectToAction(nameof(Anticipo), new { id }));", controller);
        Assert.Contains("return this.VolverO(returnUrl, RedirectToAction(nameof(Detalle), new { id }));", controller);

        var js = Leer("wwwroot", "js", "cuenta-por-pagar-imputacion.js");
        Assert.Contains("'Queda sin usar '", js);
        Assert.Contains("' lo disponible.'", js);
    }

    [Fact]
    public void ConUnaSolaCuentaActivaVaElegida_ConVariasLaUltimaUsadaVaPrimeraSinElegir()
    {
        static OrigenFondosItem O(int id, string nombre) => new() { Id = id, Nombre = nombre, Activo = true };
        var una = CuentaPorPagarUiHelper.OpcionesOrigen(new[] { O(1, "Caja chica") }, ultimoUsado: 1, elegido: null, alAbrir: true);
        Assert.Equal(new[] { (1, "Caja chica", true) }, una.Select(o => (o.Id, o.Texto, o.Elegida)));

        var varias = new[] { O(1, "Caja chica"), O(2, "Banco Nación"), O(3, "Banco Galicia") };
        var alAbrir = CuentaPorPagarUiHelper.OpcionesOrigen(varias, ultimoUsado: 2, elegido: null, alAbrir: true);
        Assert.Equal(new[] { (2, "Banco Nación (la última que usaste)", false), (1, "Caja chica", false), (3, "Banco Galicia", false) },
            alAbrir.Select(o => (o.Id, o.Texto, o.Elegida)));

        // Rechazado el envío, se respeta lo elegido (también con una sola cuenta: si no se eligió, no se elige sola).
        Assert.True(CuentaPorPagarUiHelper.OpcionesOrigen(varias, 2, elegido: 3, alAbrir: false).Single(o => o.Id == 3).Elegida);
        Assert.DoesNotContain(CuentaPorPagarUiHelper.OpcionesOrigen(new[] { O(1, "Caja chica") }, null, null, alAbrir: false), o => o.Elegida);
        // Una última usada que ya no está activa no se marca.
        Assert.DoesNotContain(CuentaPorPagarUiHelper.OpcionesOrigen(varias, 9, null, true), o => o.Texto.Contains("última"));
    }

    [Fact]
    public void LaFacturaElegidaVaPrimera_YAlVolverDeUnRechazoCadaFilaQuedaDondeSeEnvio()
    {
        static ComprobanteProveedorItem F(int id) => new() { Id = id, SaldoPendiente = 100m };
        var pendientes = new[] { F(1), F(2), F(3) };
        Assert.Equal(new[] { 2, 1, 3 }, CuentaPorPagarUiHelper.OrdenPago(pendientes, 2, Array.Empty<ImputacionRequest>()).Select(p => p.Id));
        Assert.Equal(new[] { 1, 2, 3 }, CuentaPorPagarUiHelper.OrdenPago(pendientes, null, Array.Empty<ImputacionRequest>()).Select(p => p.Id));
        var enviadas = new[] { new ImputacionRequest { ComprobanteId = 3 }, new ImputacionRequest { ComprobanteId = 1 } };
        Assert.Equal(new[] { 3, 1, 2 }, CuentaPorPagarUiHelper.OrdenPago(pendientes, 2, enviadas).Select(p => p.Id));
    }

    [Theory]
    [InlineData(250.0, new[] { 100.0, 150.0, 0.0 })]
    [InlineData(80.0, new[] { 80.0, 0.0, 0.0 })]
    [InlineData(1000.0, new[] { 100.0, 200.0, 300.0 })]
    public void LaSugerenciaCompletaDeLaMasViejaALaMasNuevaHastaAgotarLoDisponible(double disponible, double[] esperado)
    {
        var pendientes = new[]
        {
            new ComprobanteProveedorItem { Id = 1, SaldoPendiente = 100m },
            new ComprobanteProveedorItem { Id = 2, SaldoPendiente = 200m },
            new ComprobanteProveedorItem { Id = 3, SaldoPendiente = 300m }
        };
        var sugerencia = CuentaPorPagarUiHelper.SugerenciaSaldoAFavor(pendientes, (decimal)disponible);
        Assert.Equal(new[] { 1, 2, 3 }, sugerencia.Select(s => s.ComprobanteId));
        Assert.Equal(esperado.Select(e => (decimal)e), sugerencia.Select(s => s.Monto ?? 0m));
        Assert.All(sugerencia.Where(s => s.Monto is not null), s => Assert.True(s.Monto > 0m));
    }

    [Theory]
    [InlineData("Registraste el pago de $ 100,00 a Abastecedora Demo Norte S.A.", "Registraste el pago de $ 100,00 a Abastecedora Demo Norte S.A.")]
    [InlineData("Usaste el adelanto en facturas de Gómez SRL", "Usaste el adelanto en facturas de Gómez SRL.")]
    public void ElAvisoTerminaConUnSoloPunto(string texto, string esperado) =>
        Assert.Equal(esperado, CuentaPorPagarUiHelper.Frase(texto));

    [Theory]
    [InlineData("/CuentaPorPagar/Pagar?proveedorId=4&returnUrl=%2FProveedor", "Volver a Registrar pago")]
    [InlineData("/CuentaPorPagar/Anticipar?proveedorId=4", "Volver a Registrar pago")]
    [InlineData("/CuentaPorPagar/Detalle/9", null)]
    [InlineData(null, null)]
    public void LaVueltaAlPagoSeNombraPorSuPantalla(string? url, string? esperado) =>
        Assert.Equal(esperado, CuentaPorPagarUiHelper.TextoVolverAlPago(url));

    /// <summary>
    /// La vista y, si las usa (también dentro de otra parcial), las parciales del módulo donde viven sus tablas y formularios: la tabla
    /// de imputación común (_CxpImputacion), la región de resultados del listado (_CxpResultados), el encabezado, la elección del
    /// proveedor y la columna «Cómo pagás» de los dos modos del pago (_PagoEncabezado, _PagoElegirProveedor, _PagoComoPagas) y la
    /// pantalla común de «Usar saldo a favor» (_UsarSaldoAFavor). <paramref name="excepto"/> deja afuera esas parciales.
    /// </summary>
    private static string ConParciales(string vista, params string[] excepto)
    {
        var parciales = new[] { "_UsarSaldoAFavor", "_PagoEncabezado", "_PagoElegirProveedor", "_PagoComoPagas", "_CxpImputacion", "_CxpResultados" }
            .Except(excepto).ToArray();
        var html = Leer("Views", "CuentaPorPagar", vista + ".cshtml");
        var incluidas = new HashSet<string>();
        bool agrego;
        do
        {
            agrego = false;
            foreach (var parcial in parciales)
            {
                if (!incluidas.Contains(parcial) && html.Contains($"<partial name=\"{parcial}\"", StringComparison.Ordinal))
                {
                    html += Leer("Views", "CuentaPorPagar", parcial + ".cshtml");
                    incluidas.Add(parcial);
                    agrego = true;
                }
            }
        } while (agrego);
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
