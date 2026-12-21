namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Contratos del formulario de «Completar o editar una venta» (_VentaWizardForm, venta-create.js, venta-page-wizard.js).
/// El mismo parcial se muestra desde Create solo cuando el servidor devuelve un alta con errores.
/// </summary>
public class VentaCreateUiContractTests
{
    [Fact]
    public void Formulario_PosteaCamposSnapshotDeTarjeta()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("name=\"DatosTarjeta.ConfiguracionTarjetaId\"", view);
        Assert.Contains("name=\"DatosTarjeta.NombreTarjeta\"", view);
        Assert.Contains("name=\"DatosTarjeta.TipoTarjeta\"", view);
        Assert.Contains("id=\"hdn-tarjeta-nombre\"", view);
        Assert.Contains("id=\"hdn-tarjeta-tipo\"", view);
    }

    [Fact]
    public void Formulario_LaFormaDePagoSeEligeUnaSolaVez_ConSuEtiqueta()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Single(System.Text.RegularExpressions.Regex.Matches(view, "id=\"select-tipo-pago\""));
        Assert.Contains("<label for=\"select-tipo-pago\">¿Cómo paga?</label>", view);
        Assert.Contains("<select asp-for=\"TipoPago\" id=\"select-tipo-pago\"", view);
    }

    [Fact]
    public void Formulario_NoMuestraAccionPagoPorItemEnTabla()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.DoesNotContain("<th class=\"py-3 px-2 text-[10px] font-bold text-slate-500 uppercase\">Tipo de pago</th>", view);
        Assert.DoesNotContain("btn-configurar-pago-item", view);
        Assert.DoesNotContain("id=\"modal-pago-item\"", view);
        Assert.DoesNotContain("id=\"select-tipo-pago-item\"", view);
        Assert.DoesNotContain("id=\"btn-guardar-pago-item\"", view);
        Assert.DoesNotContain("El tipo de pago se configura producto por producto", view);
    }

    [Fact]
    public void Formulario_MantienePanelesDePagoGeneral()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("id=\"panel-tarjeta\"", view);
        Assert.Contains("id=\"panel-cheque\"", view);
        Assert.Contains("id=\"step-panel-credito\"", view);
        Assert.Contains("id=\"panel-planes-pago\"", view);
        Assert.Contains("id=\"configuracion-pagos-global-estado\"", view);
        Assert.DoesNotContain("name=\"DatosTarjeta.ProductoCondicionPagoPlanId\"", view);
        Assert.DoesNotContain("id=\"hdn-plan-pago-id\"", view);
    }

    [Fact]
    public void Formulario_TieneSoporteSelectorProductoUnidad()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("id=\"hdn-producto-requiere-numero-serie\"", view);
        Assert.Contains("id=\"panel-selector-unidad\"", view);
        Assert.Contains("id=\"select-producto-unidad\"", view);
        Assert.Contains("<label for=\"select-producto-unidad\">", view);
        Assert.Contains("id=\"producto-unidad-error\"", view);
    }

    [Fact]
    public void Formulario_TieneAvisoSinUnidadesConLinkAGestionarUnidades()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("id=\"aviso-sin-unidades\"", view);
        Assert.Contains("id=\"link-gestionar-unidades\"", view);
        Assert.Contains("Unidades del producto</a>", view);
    }

    [Fact]
    public void Formulario_NoConservaPanelDiagnosticoCondicionesPagoSinConsumidores()
    {
        // El diagnóstico y su stub se retiraron juntos. No reintroducir DOM inerte
        // ni referencias JS a controles que ya no forman parte del flujo canónico.
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.DoesNotContain("id=\"panel-diagnostico-condiciones-pago\"", view);
        Assert.DoesNotContain("id=\"diagnostico-condiciones-pago-bloqueo\"", view);
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        Assert.DoesNotContain("panel-diagnostico-condiciones-pago", script);
        Assert.DoesNotContain("diagnostico-condiciones-pago-bloqueo", script);
        Assert.DoesNotContain("data-diagnostico-condiciones-pago", view);
        Assert.DoesNotContain("Las cuotas disponibles fueron restringidas por condiciones del producto", view);
    }

    [Fact]
    public void VentaCreateJs_PueblaSnapshotDeTarjetaDesdeTarjetaActiva()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));

        Assert.Contains("hdnTarjetaNombre.value = info.nombre", script);
        Assert.Contains("hdnTarjetaTipo.value = info.tipo", script);
        Assert.Contains("await cargarTarjetasActivas()", script);
        // Con el mismo botón: su accionConfirmacion decide si se confirma o solo se guarda.
        Assert.Contains("ventaForm.requestSubmit(boton)", script);
    }

    [Fact]
    public void VentaCreateJs_MantienePreviewRecargoDebitoComoMontoYPorcentaje()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));

        Assert.Contains("recargoDebitoPreview", script);
        Assert.Contains("function formatRecargoDebitoPreview", script);
        Assert.Contains("formatCurrency(recargo.monto)", script);
        Assert.Contains("formatPercent(recargo.porcentaje)", script);
        Assert.Contains("if (recargoDebitoPreview?.monto > 0)", script);
    }

    [Fact]
    public void VentaCreateJs_SelectorGlobalSigueFuncionandoComoPagoPrincipal()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var tipoPago = ExtractFunction(script, "function onTipoPagoChange");

        Assert.Contains("selectTipoPago?.addEventListener('change', onTipoPagoChange)", script);
        Assert.Contains("cargarConfiguracionPagosGlobal()", script);
        Assert.Contains("fetchJson('/api/ventas/configuracion-pagos-global')", script);
        Assert.Contains("aplicarMediosGlobalesAlSelector(medios)", script);
        Assert.Contains("const val = selectTipoPago.value", tipoPago);
        Assert.Contains("const isTarjeta = esTipoPagoTarjeta(val)", tipoPago);
        Assert.Contains("isTarjeta ? show(panelTarjeta) : hide(panelTarjeta)", tipoPago);
        Assert.Contains("const isCredito = esTipoPagoCredito(val)", tipoPago);
        Assert.Contains("isCredito ? show(panelCredito) : hide(panelCredito)", tipoPago);
        Assert.Contains("renderDetalles()", tipoPago);
    }

    [Fact]
    public void VentaCreateJs_SigueUsandoSelectTipoPago()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));

        Assert.Contains("select-tipo-pago", script);
        Assert.Contains("selectTipoPago?.addEventListener('change', onTipoPagoChange)", script);
    }

    [Fact]
    public void VentaCreateJs_ManejaMediosTarjetasPlanesGlobales()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));

        Assert.Contains("function normalizarMedioGlobal", script);
        Assert.Contains("planesGenerales", script);
        Assert.Contains("planesEspecificos", script);
        Assert.Contains("function getPlanesGlobalesDisponibles", script);
        Assert.Contains("function renderPlanesGlobalesSeleccionados", script);
        Assert.Contains("No hay planes cargados para esta forma de pago.", script);
    }

    [Fact]
    public void VentaCreateJs_ContemplaEndpointGlobalVacioOFallido()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var cargar = ExtractFunction(script, "async function cargarConfiguracionPagosGlobal");

        Assert.Contains("No hay formas de pago activas. Avisale a quien administra el sistema.", cargar);
        Assert.Contains("No se pudieron traer los planes de pago. Recargá la página antes de seguir.", cargar);
        Assert.Contains("catch", cargar);
    }

    [Fact]
    public void VentaCreateJs_AplicarMediosGlobalesConservaFallbackCuandoListaVacia()
    {
        // Cuando la API devuelve medios vacíos, el selector no debe vaciarse.
        // El guard medios.length === 0 preserva las opciones renderizadas por Razor.
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var fn = ExtractFunction(script, "function aplicarMediosGlobalesAlSelector");

        Assert.Contains("medios.length === 0", fn);
    }

    [Fact]
    public void VentaCreateJs_ConfiguracionPagosGlobalDisponibleSoloCuandoHayMediosActivos()
    {
        // configuracionPagosGlobalDisponible debe ser false cuando medios es vacío.
        // Así las rutas gated por el flag (selector de tarjeta, planes, límites de cuotas)
        // no ejecutan con datos vacíos y el fallback a Razor/API propia funciona correctamente.
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var cargar = ExtractFunction(script, "async function cargarConfiguracionPagosGlobal");

        Assert.Contains("configuracionPagosGlobalDisponible = medios.length > 0", cargar);
    }

    [Fact]
    public void VentaCreateJs_NoRenderizaBotonPagoPorItem()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var render = ExtractFunction(script, "function renderDetalles");

        Assert.DoesNotContain("btn-configurar-pago-item", render);
        Assert.DoesNotContain("openModalPagoItem(parseInt", render);
        Assert.DoesNotContain("Tipo de pago:", render);
    }

    [Fact]
    public void VentaCreateJs_CargaUnidadesDisponiblesParaProductoTrazable()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));

        Assert.Contains("data-requiere-numero-serie", script);
        Assert.Contains("async function cargarUnidadesDisponibles", script);
        Assert.Contains("/api/productos/${productoId}/unidades-disponibles", script);
        Assert.Contains("cargarUnidadesDisponibles(parseInt(hdnProductoId?.value))", script);
    }

    [Fact]
    public void VentaCreateJs_MuestraAvisoConLinkCuandoNoHayUnidades()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var cargar = ExtractFunction(script, "async function cargarUnidadesDisponibles");
        var agregar = ExtractFunction(script, "btnAgregarProducto?.addEventListener");

        // DOM refs presentes
        Assert.Contains("avisoSinUnidades", script);
        Assert.Contains("linkGestionarUnidades", script);

        // cargarUnidadesDisponibles muestra aviso con link cuando lista vacía
        Assert.Contains("disponibles.length === 0", cargar);
        Assert.Contains("/Producto/Unidades/${productoId}", cargar);
        Assert.Contains("show(avisoSinUnidades)", cargar);
        Assert.Contains("Este producto no tiene unidades disponibles.", cargar);

        // limpiarSelectorUnidad oculta el aviso al cambiar producto
        Assert.Contains("hide(avisoSinUnidades)", script);

        // btnAgregarProducto también muestra aviso cuando selector está deshabilitado
        Assert.Contains("show(avisoSinUnidades)", agregar);
        Assert.Contains("/Producto/Unidades/", agregar);
        Assert.Contains("Este producto no tiene unidades disponibles.", agregar);
    }

    [Fact]
    public void VentaCreateJs_RenderizaYValidaSelectorProductoUnidad()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var agregar = ExtractFunction(script, "btnAgregarProducto?.addEventListener");
        var render = ExtractFunction(script, "function renderDetalles");
        var unidadLinea = ExtractFunction(script, "function renderUnidadLinea");
        var submit = ExtractFunction(script, "ventaForm.addEventListener");

        Assert.Contains("const productoUnidadId = origenEsUnidad", agregar);
        Assert.Contains("Elegí qué unidad se lleva.", agregar);
        Assert.Contains("Este producto no tiene unidades disponibles.", agregar);
        Assert.Contains("unidadesSeleccionadasExcepto(productoUnidadId)", agregar);
        Assert.Contains("cantidad !== 1", agregar);
        Assert.Contains("Detalles[${i}].ProductoUnidadId", render);
        Assert.Contains("renderUnidadLinea(d, i)", render);
        Assert.Contains("Unidad: ${esc(d.productoUnidadLabel || d.productoUnidadId)}", unidadLinea);
        Assert.Contains("trazableSinUnidad", submit);
        Assert.Contains("unidadesDuplicadas", submit);
    }

    [Fact]
    public void VentaCreateJs_PermiteAsignarUnidadFisicaSobreLineaExistente()
    {
        // Sin esto, la única salida ante "No hay stock no trazado suficiente" era
        // eliminar la línea y volver a agregarla eligiendo el origen "Unidad física".
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var unidadLinea = ExtractFunction(script, "function renderUnidadLinea");
        var editor = ExtractFunction(script, "async function abrirEditorUnidadLinea");
        var aplicar = ExtractFunction(script, "function aplicarUnidadLinea");
        var quitar = ExtractFunction(script, "function quitarUnidadLinea");

        Assert.Contains("data-asignar-unidad", unidadLinea);
        Assert.Contains("data-quitar-unidad", unidadLinea);
        Assert.Contains("Elegir unidad", unidadLinea);

        Assert.Contains("/api/productos/${detalle.productoId}/unidades-disponibles", editor);
        Assert.Contains("unidadesSeleccionadasExcepto(u.id ?? u.Id, index)", editor);

        Assert.Contains("unidadesSeleccionadasExcepto(unidadId, index)", aplicar);
        Assert.Contains("detalle.cantidad !== 1", aplicar);
        Assert.Contains("renderDetalles()", aplicar);

        // La unidad no se puede soltar en productos con trazabilidad obligatoria.
        Assert.Contains("detalle.requiereNumeroSerie", quitar);

        Assert.Contains("data-confirmar-unidad", script);
        Assert.Contains("data-cancelar-unidad", script);
    }

    [Fact]
    public void VentaCreateJs_MarcaStockCriticoEnElBuscadorDeProductos()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var estadoStock = ExtractFunction(script, "function calcularEstadoStock");

        Assert.Contains("Sin stock", estadoStock);
        Assert.Contains("Stock bajo", estadoStock);
        Assert.Contains("p.stockMinimo", estadoStock);
        Assert.Contains("UMBRAL_STOCK_BAJO_SIN_MINIMO", estadoStock);
        // Con trazabilidad individual lo vendible son las unidades físicas.
        Assert.Contains("p.unidadesEnStock", estadoStock);

        Assert.Contains("data-estado-stock=\"${estadoStock.estado}\"", script);
        Assert.Contains("venta-producto-opcion__badge", script);

        var css = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "css", "venta-page-wizard.css"));
        Assert.Contains("[data-estado-stock=\"sin-stock\"]", css);
        Assert.Contains("[data-estado-stock=\"stock-bajo\"]", css);
    }

    [Fact]
    public void Buscadores_MuestranNombreCodigoYStock_TambienEnTelefono()
    {
        // En una versión anterior una regla de teléfono dejaba el buscador de productos sin nombre, código ni descripción.
        var css = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "css", "venta-page-wizard.css"));
        Assert.DoesNotMatch(@"venta-buscador__(nombre|dato|precio|opcion)[^{}]*\{[^}]*display:\s*none", css);
    }

    [Fact]
    public void VentaCreateJs_ModalPagoPorItemQuedaSinEntradaDesdeNuevaVenta()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));

        Assert.DoesNotContain("async function openModalPagoItem", script);
        Assert.DoesNotContain("function guardarPagoItem", script);
        Assert.DoesNotContain("function closeModalPagoItem", script);
        Assert.DoesNotContain("modal-pago-item", script);
        Assert.DoesNotContain("btnGuardarPagoItem?.addEventListener", script);
        Assert.DoesNotContain("selectTipoPagoItem?.addEventListener", script);
    }

    [Fact]
    public void VentaCreateJs_NoLlamaMediosPagoPorProductoDesdeNuevaVenta()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));

        Assert.DoesNotContain("GetMediosPagoPorProducto", script);
        Assert.DoesNotContain("async function cargarMediosPagoPorProducto", script);
        Assert.DoesNotContain("function poblarSelectTipoPagoItem", script);
        Assert.DoesNotContain("function obtenerPlanesParaItem", script);
    }

    [Fact]
    public void VentaCreateJs_NoLlamaDiagnosticoCondicionesPagoDesdeNuevaVenta()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));

        Assert.DoesNotContain("DiagnosticarCondicionesPagoCarrito", script);
        Assert.DoesNotContain("function diagnosticarCondicionesPagoCarrito", script);
        Assert.DoesNotContain("programarDiagnosticoCondicionesPago", script);
        Assert.DoesNotContain("diagnosticoCondicionesTimer", script);
    }

    [Fact]
    public void VentaCreateJs_NoGeneraHiddenInputsPagoPorDetalle()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var render = ExtractFunction(script, "function renderDetalles");

        Assert.DoesNotContain("Detalles[${i}].TipoPago", render);
        Assert.DoesNotContain("Detalles[${i}].ProductoCondicionPagoPlanId", render);
        Assert.DoesNotContain("ProductoCondicionPagoPlanId", script);
        Assert.DoesNotContain("hdn-plan-pago-id", script);
        Assert.DoesNotContain("if (d.tipoPago != null)", render);
        Assert.DoesNotContain("if (d.planId != null)", render);
    }

    [Fact]
    public void VentaCreateJs_PreviewNoEnviaPagoPorDetalle()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var recalcular = ExtractFunction(script, "async function recalcularTotales");

        Assert.Contains("await postJson('/api/ventas/CalcularTotalesVenta', body)", recalcular);
        Assert.DoesNotContain("tipoPago: d.tipoPago", recalcular);
        Assert.DoesNotContain("productoCondicionPagoPlanId", recalcular);
        Assert.Contains("tarjetaId: tarjetaId", recalcular);
    }

    [Fact]
    public void VentaCreateJs_DetalleEstadoYaNoInicializaPagoPorItem()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));

        Assert.DoesNotContain("tipoPago: null", script);
        Assert.DoesNotContain("planId: null", script);
        Assert.DoesNotContain("planCuotas: null", script);
        Assert.DoesNotContain("planAjustePct: null", script);
    }

    [Fact]
    public void VentaCreate_ConfirmacionBackendSigueSinResolverCondicionesPagoPorProductoDesdeController()
    {
        var controller = File.ReadAllText(Path.Combine(FindRepoRoot(), "Controllers", "VentaController.cs"));
        var createPost = ExtractFunction(controller, "public async Task<IActionResult> Create([FromForm] VentaViewModel viewModel)");

        Assert.Contains("var venta = await _ventaService.CreateAsync(viewModel);", createPost);
        Assert.DoesNotContain("DiagnosticarCondicionesPagoCarrito", createPost);
        Assert.DoesNotContain("ICondicionesPagoCarritoResolver", createPost);
    }

    [Fact]
    public void VentaCreateJs_NoConservaHelpersDelModalPagoPorItem()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));

        Assert.DoesNotContain("function formatearEtiquetaPlanConSubtotal", script);
        Assert.DoesNotContain("function actualizarResumenPlanSeleccionado", script);
        Assert.DoesNotContain("plan-pago-item-btn", script);
    }

    [Fact]
    public void VentaApiController_NoConservaEndpointLegacyGetMediosPagoPorProducto()
    {
        var controller = File.ReadAllText(Path.Combine(FindRepoRoot(), "Controllers", "VentaApiController.cs"));

        Assert.DoesNotContain("GetMediosPagoPorProducto", controller);
        Assert.DoesNotContain("public async Task<IActionResult> GetMediosPagoPorProducto", controller);
        Assert.DoesNotContain("ObtenerMediosPorProductoAsync", controller);
    }

    [Fact]
    public void VentaApiController_NoConservaEndpointLegacyDiagnosticarCondicionesPagoCarrito()
    {
        var controller = File.ReadAllText(Path.Combine(FindRepoRoot(), "Controllers", "VentaApiController.cs"));

        Assert.DoesNotContain("DiagnosticarCondicionesPagoCarrito", controller);
        Assert.DoesNotContain("ICondicionesPagoCarritoResolver", controller);
    }

    [Fact]
    public void VentaCreateJs_RenderizaStockBreakdown()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var fn = ExtractFunction(script, "function renderStockInfo");

        Assert.Contains("Stock total:", fn);
        Assert.Contains("Identificadas:", fn);
        Assert.Contains("Sin identificar:", fn);
        Assert.Contains("unidadesEnStock", fn);
        Assert.Contains("stockSinIdentificar", fn);
    }

    [Fact]
    public void VentaCreateJs_MuestraAdvertenciaConciliacionSiStockSinIdentificarNegativo()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var fn = ExtractFunction(script, "function renderStockInfo");

        Assert.Contains("stockSinIdentificar < 0", fn);
        Assert.Contains("Revisar conciliación", fn);
    }

    // ── VENTAS-UX-1F — mobile sticky footer y barra de resumen ─────────────

    [Fact]
    public void Resumen_TotalAvisosYBotones_EstanEnUnaSolaBarraDentroDelFormulario()
    {
        var view = ReadComposedView("Edit_tw.cshtml");
        var barra = Barra(view);

        Assert.Contains("data-mobile-total>", barra);
        Assert.Contains("Total a cobrar", barra);
        foreach (var hook in new[] { "data-side-cliente", "data-side-pago", "data-side-entrega" })
            Assert.Contains(hook, barra);
        Assert.True(view.IndexOf("<form id=\"venta-form\"", StringComparison.Ordinal) < view.IndexOf(barra, StringComparison.Ordinal));
        Assert.True(view.IndexOf(barra, StringComparison.Ordinal) < view.IndexOf("</form>", StringComparison.Ordinal));
    }

    [Fact]
    public void Resumen_LosAvisosNoVivenDentroDeUnPaso_ParaVerseSiempre()
    {
        // Defecto corregido: #venta-create-feedback-slot estaba dentro del paso Crédito y los avisos no se veían en los demás.
        var view = ReadComposedView("Edit_tw.cshtml");
        var barra = Barra(view);

        Assert.Contains("id=\"venta-create-feedback-slot\"", barra);
        Assert.Contains("id=\"venta-importes-estado\"", barra);
        Assert.Matches("id=\"wizard-feedback\"[^>]*role=\"alert\"", barra);
        Assert.DoesNotContain("data-paso=", barra);
    }

    [Fact]
    public void Resumen_VolverYContinuarNoEnvian_YElDeConfirmarNuncaNaceDeshabilitado()
    {
        var barra = Barra(ReadComposedView("Edit_tw.cshtml"));

        Assert.Matches("<button type=\"button\"[^>]*data-wizard-back", barra);
        Assert.Matches("<button type=\"button\"[^>]*data-wizard-next", barra);
        // El name/value del botón que envía viaja con el formulario: deshabilitado se perdería.
        Assert.Matches("<button type=\"submit\" id=\"btn-confirmar\" name=\"accionConfirmacion\"", barra);
        Assert.DoesNotMatch("<button[^>]*\\sdisabled", barra);
    }

    [Fact]
    public void Formulario_TotalesConservanSusIds()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("id=\"total-final\"", view);
        Assert.Contains("id=\"total-subtotal\"", view);
        Assert.Contains("id=\"total-descuento\"", view);
        Assert.Contains("id=\"total-iva\"", view);
    }

    [Fact]
    public void Formulario_HiddenInputsTotalesConservados()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("id=\"hdn-subtotal\"", view);
        Assert.Contains("id=\"hdn-descuento\"", view);
        Assert.Contains("id=\"hdn-iva\"", view);
        Assert.Contains("id=\"hdn-total\"", view);
    }

    [Fact]
    public void Formulario_BtnConfirmarPrincipalConservado()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("id=\"btn-confirmar\"", view);
        Assert.Contains("type=\"submit\"", view);
    }

    // Resumen, avisos y botones: columna derecha desde 1280 px, barra inferior por debajo.
    private static string Barra(string view)
    {
        var inicio = view.IndexOf("<aside class=\"erp-barra-accion venta-resumen\"", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "Falta la barra de resumen.");
        return view[inicio..view.IndexOf("</aside>", inicio, StringComparison.Ordinal)];
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (current != null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TheBuryProyect.csproj")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("No se encontro la raiz del repositorio.");
    }

    // Micro-lote 7 (paridad): el cuerpo del wizard vive en el parcial compartido
    // _VentaWizardForm.cshtml, reutilizado por Create_tw y Edit_tw. Las aserciones de
    // contrato se hacen sobre la composición vista fina + parcial.
    private static string ReadComposedView(string viewFile)
    {
        var root = FindRepoRoot();
        var view = File.ReadAllText(Path.Combine(root, "Views", "Venta", viewFile));
        Assert.Contains("<partial name=\"_VentaWizardForm\" model=\"Model\" />", view);
        var partial = File.ReadAllText(Path.Combine(root, "Views", "Venta", "_VentaWizardForm.cshtml"));
        return view + "\n" + partial;
    }

    // ── Fase 7.1B — MercadoPago DatosTarjeta UI contract ────────────────

    [Fact]
    public void VentaCreateJs_TrataMercadoPagoComoMedioConPlanes_PeroNoPanelTarjeta()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));

        var esTarjeta = ExtractFunction(script, "function esTipoPagoTarjeta");
        var conPlanes = ExtractFunction(script, "function esTipoPagoConPlanes");

        // MercadoPago included in esTipoPagoConPlanes → puede tener planes globales
        Assert.Contains("TIPO_PAGO.MercadoPago", conPlanes);

        // MercadoPago NOT included in esTipoPagoTarjeta → no usa selector de tarjeta del catálogo
        Assert.DoesNotContain("MercadoPago", esTarjeta);
    }

    [Fact]
    public void VentaCreateJs_MercadoPago_SetNombreTarjetaYTipoDebitoEnHiddenInputs()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var onTipoPagoChange = ExtractFunction(script, "function onTipoPagoChange");

        // MercadoPago no usa ConfiguracionTarjeta; TipoTarjeta queda como Debito para no identificarlo como credito.
        Assert.Contains("TIPO_PAGO.MercadoPago", onTipoPagoChange);
        Assert.Contains("hdnTarjetaNombre.value = 'Mercado Pago'", onTipoPagoChange);
        Assert.Contains("hdnTarjetaTipo.value = TIPO_TARJETA.Debito", onTipoPagoChange);
        Assert.DoesNotContain("hdnTarjetaTipo.value = '1'", onTipoPagoChange);
        Assert.Contains("Debito: '0'", script);
    }

    [Fact]
    public void VentaCreateView_MercadoPago_TieneHiddenInputsParaDatosTarjeta()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        // Los hidden inputs que envían DatosTarjeta (incluso para MercadoPago) deben estar presentes
        Assert.Contains("name=\"DatosTarjeta.NombreTarjeta\"", view);
        Assert.Contains("name=\"DatosTarjeta.TipoTarjeta\"", view);
        Assert.Contains("name=\"DatosTarjeta.ConfiguracionPagoPlanId\"", view);
        Assert.Contains("id=\"hdn-configuracion-pago-plan-id\"", view);
    }

    [Fact]
    public void VentaCreateJs_MercadoPago_RenderizaPlanesGlobales_CuandoConfigDisponible()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var onTipoPagoChange = ExtractFunction(script, "function onTipoPagoChange");

        // Los medios no-tarjeta (incluido MercadoPago) disparan renderPlanesGlobalesSeleccionados
        Assert.Contains("if (!isTarjeta && configuracionPagosGlobalDisponible)", onTipoPagoChange);
        Assert.Contains("renderPlanesGlobalesSeleccionados()", onTipoPagoChange);
    }

    [Fact]
    public void VentaCreateJs_Efectivo_Transferencia_NoActivanPlanesGlobales()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var conPlanes = ExtractFunction(script, "function esTipoPagoConPlanes");

        // Efectivo y Transferencia no están en esTipoPagoConPlanes → no renderizan planes
        Assert.DoesNotContain("TIPO_PAGO.Efectivo", conPlanes);
        Assert.DoesNotContain("TIPO_PAGO.Transferencia", conPlanes);
    }

    [Fact]
    public void VentaCreateJs_TarjetaCredito_Debito_UsanEsTipoPagoTarjeta()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var esTarjeta = ExtractFunction(script, "function esTipoPagoTarjeta");

        Assert.Contains("TIPO_PAGO.TarjetaCredito", esTarjeta);
        Assert.Contains("TIPO_PAGO.TarjetaDebito", esTarjeta);
        Assert.Contains(
            "return tipoPago === TIPO_PAGO.TarjetaCredito || tipoPago === TIPO_PAGO.TarjetaDebito;",
            esTarjeta);
    }

    [Fact]
    public void VentaViewBagBuilder_NoExponeTipoPagoTarjetaEnSelectorFallbackNuevo()
    {
        var source = File.ReadAllText(Path.Combine(FindRepoRoot(), "Helpers", "VentaViewBagBuilder.cs"));

        Assert.Contains("CrearTiposPagoParaVenta", source);
        Assert.Contains("TipoPago.Tarjeta", source);
        Assert.Contains("tipoPagoSeleccionado != TipoPago.Tarjeta", source);
        Assert.Contains("Tarjeta (historico)", source);
    }

    [Fact]
    public void LimpiarModelState_TrataMercadoPagoComoEsTarjeta_ConservaDatosTarjeta()
    {
        var controller = File.ReadAllText(Path.Combine(FindRepoRoot(), "Controllers", "VentaController.cs"));
        var limpiar = ExtractFunction(controller, "private void LimpiarModelStateSegunTipoPago");

        // MercadoPago se trata como esTarjeta → no limpia DatosTarjeta del ModelState
        Assert.Contains("TipoPago.MercadoPago", limpiar);
    }

    [Fact]
    public void VentaCreate_View_TieneBotonOAccionAgregarProducto()
    {
        var view = ReadComposedView("Edit_tw.cshtml");
        Assert.True(
            view.Contains("id=\"btn-agregar-produto\"") || view.Contains("id=\"btn-agregar-producto\""),
            "Se esperaba id btn-agregar-produto o btn-agregar-producto en Create_tw.cshtml");
    }

    [Fact]
    public void VentaCreateJs_ContieneHandlerAgregarProducto()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        Assert.Contains("btnAgregarProducto?.addEventListener", script);
        Assert.Contains("renderDetalles()", script);
        Assert.Contains("recalcularTotales()", script);
    }

    // ── Carlos cleanup: defensive JS + tabla modal ──────────────────────

    [Fact]
    public void VentaCreateJs_UsaNullGuardParaHdnProductoRequiereNumeroSerie()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        Assert.Contains("if (hdnProductoRequiereNumeroSerie)", script);
        Assert.Contains("hdnProductoRequiereNumeroSerie.value = requiereNumeroSerie ? 'true' : 'false';", script);
    }

    // ── Fase Kira — Advertencia stock sin identificar ────────────────────

    [Fact]
    public void VentaCreate_View_ContieneAdvertenciaStockSinIdentificar()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("id=\"advertencia-stock-sin-identificar\"", view);
    }

    [Fact]
    public void VentaCreateJs_ContieneFuncionActualizarAdvertenciaStockSinIdentificar()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));

        Assert.Contains("function actualizarAdvertenciaStockSinIdentificar", script);
        Assert.Contains("advertenciaStockSinIdentificar", script);
    }

    [Fact]
    public void VentaCreateJs_AdvertenciaEvaluaCantidadMayorAStockSinIdentificar()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var fn = ExtractFunction(script, "function actualizarAdvertenciaStockSinIdentificar");

        Assert.Contains("cantidad > productoActualStockSinIdentificar", fn);
        Assert.Contains("productoActualStockSinIdentificar < 0", fn);
    }

    [Fact]
    public void VentaCreateJs_AdvertenciaSoloParaNoTrazablesConUnidades()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var fn = ExtractFunction(script, "function actualizarAdvertenciaStockSinIdentificar");

        Assert.Contains("requiereNumeroSerie", fn);
        Assert.Contains("productoActualUnidadesEnStock", fn);
    }

    [Fact]
    public void VentaCreateJs_AdvertenciaNoBloqueaAgregarProducto()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var submit = ExtractFunction(script, "ventaForm.addEventListener");

        // El submit/confirm no bloquea por la advertencia de stock sin identificar
        Assert.DoesNotContain("advertenciaStockSinIdentificar", submit);
        Assert.DoesNotContain("productoActualStockSinIdentificar", submit);
    }

    // ── VENTAS-UX-1C — copy y accesibilidad ─────────────────────────────

    [Fact]
    public void Formulario_PanelAlertaMoraTieneRoleAlert()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        var idx = view.IndexOf("id=\"panel-alerta-mora\"", StringComparison.Ordinal);
        Assert.True(idx >= 0, "Se esperaba id panel-alerta-mora en la vista.");
        var context = view[idx..(idx + 200)];
        Assert.Contains("role=\"alert\"", context);
    }

    [Fact]
    public void Formulario_PanelCupoInsuficienteTieneRoleAlert()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        var idx = view.IndexOf("id=\"panel-cupo-insuficiente\"", StringComparison.Ordinal);
        Assert.True(idx >= 0, "Se esperaba id panel-cupo-insuficiente en la vista.");
        var context = view[idx..(idx + 200)];
        Assert.Contains("role=\"alert\"", context);
    }

    [Fact]
    public void Formulario_LabelesTarjetaCuotasAutorizacionTienenFor()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("for=\"select-tarjeta\"", view);
        Assert.Contains("for=\"select-cuotas-tarjeta\"", view);
        Assert.Contains("for=\"txt-num-autorizacion-tarjeta\"", view);
    }

    // ── VENTAS-UX-1E-A — accesibilidad botones dinámicos en renderDetalles ─────────────

    [Fact]
    public void VentaCreateJs_RenderDetalles_BtnEliminarTieneAriaLabel()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var render = ExtractFunction(script, "function renderDetalles");

        Assert.Contains("btn-eliminar-detalle", render);
        Assert.Contains("aria-label=", render);
    }

    [Fact]
    public void VentaCreateJs_RenderDetalles_BtnEliminarAriaLabelUsaEscParaNombre()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var render = ExtractFunction(script, "function renderDetalles");

        // aria-label usa esc() para escapar el nombre — protege contra XSS en atributo
        Assert.Contains("esc(d.nombre)", render);
        Assert.Contains("aria-label=", render);
    }

    [Fact]
    public void VentaCreateJs_RenderDetalles_BtnEliminarConservaClasesYDataIndex()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var render = ExtractFunction(script, "function renderDetalles");

        Assert.Contains("btn-eliminar-detalle", render);
        Assert.Contains("data-index=", render);
        Assert.Contains("type=\"button\"", render);
    }

    [Fact]
    public void VentaCreateJs_FuncionEscExiste()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));

        Assert.Contains("function esc(", script);
        Assert.Contains(".replaceAll('\"', '&quot;')", script);
    }

    // ── VENTAS-UX-1E-B — escape seguro en celdas dinámicas de renderDetalles ─────────────

    [Fact]
    public void VentaCreateJs_RenderDetalles_CeldaCodigoUsaEsc()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var render = ExtractFunction(script, "function renderDetalles");

        // d.codigo se escapa antes de interpolarse en HTML — protege contra XSS en celda
        Assert.Contains("esc(d.codigo)", render);
    }

    [Fact]
    public void VentaCreateJs_RenderDetalles_CeldaNombreUsaEscEnContenido()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var render = ExtractFunction(script, "function renderDetalles");

        // esc(d.nombre) debe aparecer >= 2 veces: en contenido de celda y en aria-label del botón
        var count = render.Split("esc(d.nombre)").Length - 1;
        Assert.True(count >= 2, "esc(d.nombre) debe usarse en la celda de nombre y en el aria-label del botón eliminar.");
    }

    // ── VENTAS-UX-1G — resumen pre-confirmación ─────────────────────────

    [Fact]
    public void Formulario_PanelDocumentacionFaltanteTieneRoleAlert()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        var idx = view.IndexOf("id=\"panel-documentacion-faltante\"", StringComparison.Ordinal);
        Assert.True(idx >= 0, "Se esperaba id panel-documentacion-faltante en la vista.");
        var context = view[idx..(idx + 120)];
        Assert.Contains("role=\"alert\"", context);
    }

    [Fact]
    public void Revisar_CadaBloqueTieneSuBotonCambiar_ConNombrePropio()
    {
        var view = ReadComposedView("Edit_tw.cshtml");
        var revisar = view[view.IndexOf("id=\"paso-revisar\"", StringComparison.Ordinal)..];

        foreach (var paso in new[] { "productos", "pago", "entrega" })
            Assert.Matches($"<button type=\"button\"[^>]*data-ir-paso=\"{paso}\" aria-label=\"Cambiar [^\"]+\">Cambiar</button>", revisar);
    }

    // ── VENTAS-UX-MAINT-1 — labels accesibles en Create_tw ─────────────

    [Fact]
    public void Formulario_LabelBuscarClienteTieneFor()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("for=\"input-buscar-cliente\"", view);
        Assert.Contains("id=\"input-buscar-cliente\"", view);
    }

    [Fact]
    public void Formulario_LabelFechaOperacionTieneFor()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("for=\"FechaVenta\"", view);
        Assert.Contains("asp-for=\"FechaVenta\"", view);
    }

    // ── Vendedor fijo = usuario logueado (sin selector ni display en la UI) ──
    // El vendedor ya no se selecciona ni se muestra en el form; siempre es el
    // usuario logueado y el backend lo resuelve (ResolverVendedorAsync).

    [Fact]
    public void Formulario_VendedorEsUsuarioLogueado_SinSelectorDeDelegacion()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.DoesNotContain("asp-for=\"VendedorUserId\"", view);
        Assert.DoesNotContain("id=\"VendedorUserId\"", view);
        Assert.DoesNotContain("Seleccione vendedor", view);
    }

    [Fact]
    public void IndexView_NuevaVentaNavegaACreateSinHookModal()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Index_tw.cshtml"));

        Assert.Contains("asp-controller=\"Venta\" asp-action=\"Create\"", view);
        Assert.Contains("Nueva venta", view);
        Assert.DoesNotContain("id=\"btn-abrir-modal-crear-venta\"", view);
        Assert.DoesNotContain("VentaCrearModal.open()", view);
        Assert.DoesNotContain("data-venta-modal-target=\"crear-venta\"", view);
    }

    [Fact]
    public void IndexView_NoRenderizaCrearVentaModalNiCargaScriptsDelModal()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Index_tw.cshtml"));

        Assert.DoesNotContain("<partial name=\"_VentaCrearModal\" />", view);
        Assert.DoesNotContain("venta-crear-modal.js", view);
        Assert.DoesNotContain("venta-modal-rework.js", view);
        Assert.DoesNotContain("venta-create.js", view);
    }

    [Fact]
    public void VentaCreateJs_ActualizarResumenOperacion_EscribeElOrigenDelResumen()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var fn     = ExtractFunction(script, "function actualizarResumenOperacion");

        // venta-page-wizard.js copia estos dos nodos al resumen fijo y a «Revisar».
        Assert.Contains("if (heroTipoPago)", fn);
        Assert.Contains("if (heroCliente)", fn);
        Assert.Contains("data-rev-pago-detalle", fn);
    }

    // ── KIRA-VENTAS-PAGE-REWORK-1A — pagina wizard /Venta/Create ─────────────

    [Fact]
    public void Formulario_EsUnaPagina_NoUnaVentanaEmergente()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("id=\"venta-edit-page\"", view);
        Assert.Contains("data-venta-pasos data-paso-activo=\"@pasoInicial\"", view);
        Assert.DoesNotContain("id=\"modal-crear-venta\"", view);
        Assert.DoesNotContain("id=\"modal-crear-venta-backdrop\"", view);
        Assert.DoesNotContain("id=\"btn-cerrar-modal-crear-venta\"", view);
        Assert.DoesNotContain("id=\"modal-confirmar-operacion\"", view);
    }

    [Fact]
    public void Formulario_FormSiguePosteandoCreateNativo()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        // El form ahora vive en el parcial compartido y postea con action dinámica
        // (@formAction = "Create" en creación). Contrato de post nativo preservado.
        Assert.Contains("id=\"venta-form\"", view);
        Assert.Contains("asp-action=\"@formAction\"", view);
        Assert.Contains("var formAction = esEdicion ? \"Edit\" : \"Create\"", view);
        Assert.Contains("@Html.AntiForgeryToken()", view);
        Assert.DoesNotContain("CreateAjax", view);
        Assert.DoesNotContain("VentaCrearModal.submit()", view);
    }

    [Fact]
    public void Formulario_TieneCuatroPasos_ConSuTituloEIndicador()
    {
        var view = ReadComposedView("Edit_tw.cshtml");
        // El último paso promete confirmar solo a quien puede cobrar la venta.
        Assert.Contains("(Clave: \"revisar\", Nombre: puedeCobrar || !esEdicion ? \"Revisar y confirmar\" : \"Revisar\")", view);
        Assert.Contains("Paso 4 de 4 · @pasos[3].Nombre</h2>", view);
        view = view.Replace("puedeCobrar || !esEdicion ? \"Revisar y confirmar\" : \"Revisar\"", "\"Revisar y confirmar\"")
            .Replace("@pasos[3].Nombre", "Revisar y confirmar");
        var pasos = new[] { ("productos", "Productos y cliente"), ("pago", "Forma de pago"), ("entrega", "Entrega"), ("revisar", "Revisar y confirmar") };

        var anterior = -1;
        for (var i = 0; i < pasos.Length; i++)
        {
            var (clave, nombre) = pasos[i];
            Assert.Contains($"(Clave: \"{clave}\", Nombre: \"{nombre}\")", view);
            Assert.Contains($"id=\"paso-{clave}\" data-paso=\"{clave}\" aria-labelledby=\"paso-{clave}-titulo\"", view);
            // El título recibe el foco al cambiar de paso.
            Assert.Matches($"<h2 id=\"paso-{clave}-titulo\"[^>]*tabindex=\"-1\">Paso {i + 1} de 4 · {nombre}</h2>", view);
            var posicion = view.IndexOf($"id=\"paso-{clave}\"", StringComparison.Ordinal);
            Assert.True(posicion > anterior, $"El paso {clave} está fuera de orden.");
            anterior = posicion;
        }

        // moneda-cobro.js vuelve a «Forma de pago» con un clic en [data-step="pago"].
        Assert.Contains("data-step=\"@pasos[i].Clave\"", view);
        Assert.Contains("aria-current=\"@(pasos[i].Clave == pasoInicial ? \"step\" : null)\"", view);
    }

    [Fact]
    public void Formulario_AbreEnElPasoConElError_ElPedidoOElPrimeroIncompleto()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("var pasoInicial = pasoConError ?? pasoDelMensaje ?? pasoPedido ?? primerIncompleto;", view);
        // ?paso= es una lista cerrada: se compara contra los cuatro pasos y nunca se escribe tal cual en la página.
        Assert.Contains("var pasoPedido = pasos.Select(p => p.Clave).FirstOrDefault(p => p == Context.Request.Query[\"paso\"]);", view);
    }

    [Fact]
    public void CreateWizard_NoCreaBorradoresDeCreditoDesdeElNavegador()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));

        Assert.DoesNotContain("/Venta/CreateAjax", script);
        Assert.DoesNotContain("borradorCreditoVentaId", script);
        Assert.DoesNotContain("form-configurar-credito", script);
        Assert.DoesNotContain("ventaForm.setAttribute('action', '/Venta/Confirmar')", script);

        var view = ReadComposedView("Edit_tw.cshtml");
        Assert.Contains("id=\"step-panel-credito\"", view);
    }

    [Fact]
    public void Formulario_ConservaContratosCriticosDeVenta()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        foreach (var id in new[]
        {
            "venta-form", "btn-confirmar", "input-buscar-cliente", "dropdown-clientes",
            "hdn-cliente-id", "info-cliente", "input-buscar-producto", "dropdown-productos",
            "panel-agregar-producto", "hdn-producto-id", "txt-cantidad", "txt-descuento-item",
            "btn-agregar-producto", "tbody-detalles", "detalles-hidden-inputs",
            "select-tipo-pago", "total-subtotal", "total-descuento", "total-iva",
            "total-final", "hdn-subtotal", "hdn-descuento", "hdn-iva", "hdn-total",
            "panel-alerta-mora", "panel-cupo-insuficiente", "panel-documentacion-faltante",
            "Observaciones"
        })
        {
            Assert.Contains($"id=\"{id}\"", view);
        }

        Assert.Contains("asp-for=\"AplicarExcepcionDocumental\"", view);
        Assert.Contains("asp-for=\"MotivoExcepcionDocumentalCreate\"", view);
    }

    [Fact]
    public void Formulario_ConservaHooksDeSidebarRevisionYMobileSummary()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        foreach (var hook in new[]
        {
            "data-side-cliente", "data-side-pago", "data-side-entrega",
            "data-side-subtotal", "data-side-descuento", "data-side-iva", "data-side-total",
            "data-rev-cliente", "data-rev-fecha", "data-rev-pago", "data-rev-items", "data-rev-entrega",
            "data-rev-subtotal", "data-rev-descuento", "data-rev-iva", "data-rev-total",
            "data-mobile-total"
        })
        {
            Assert.Contains(hook, view);
        }
    }

    [Fact]
    public void Formulario_CargaJsWizardDePagina()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("venta-page-wizard.js", view);
        Assert.DoesNotContain("venta-modal-rework.js", view);
        Assert.DoesNotContain("venta-crear-modal.js", view);
    }

    // VENTA-CREDITO-ARQUITECTURA-VISUAL-02 — Revisión recibe el resumen financiero
    // completo, la evaluación completa, el estado/excepciones y el slot de contrato de
    // Crédito Personal. Todos los valores son un espejo (configurar-venta-credito.js /
    // venta-page-wizard.js), nunca un segundo cálculo.

    [Fact]
    public void Formulario_RevisionTieneSeccionCreditoPersonalConHooksCompletos()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        foreach (var id in new[]
        {
            "revision-credito-personal", "rev-credito-total", "rev-credito-cuota-label",
            "rev-credito-cuota", "rev-credito-fecha", "rev-credito-precio-final",
            "rev-credito-anticipo", "rev-credito-saldo", "rev-credito-tasa",
            "rev-credito-interes", "rev-credito-gastos", "rev-credito-cuotas-sin-recargo",
            "rev-semaforo-alertas", "rev-credito-pendientes-nota",
            "revision-credito-contrato-slot"
        })
        {
            Assert.Contains($"id=\"{id}\"", view);
        }

        Assert.Contains("data-revision-detalle-financiero", view);
        Assert.Contains("data-rev-credito-excepcion", view);

        // Oculta por defecto: sólo se muestra por JS cuando el pago es Crédito Personal.
        var idx = view.IndexOf("id=\"revision-credito-personal\"", StringComparison.Ordinal);
        Assert.True(idx >= 0);
        var context = view[idx..(idx + 120)];
        Assert.Contains("hidden", context);
    }

    [Fact]
    public void Formulario_SidebarObservacionesColapsadaYVendedorCompacto()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        // Observaciones sigue siendo el mismo textarea/binding, ahora dentro de <details>.
        Assert.Contains("asp-for=\"Observaciones\"", view);
        Assert.Contains("id=\"Observaciones\"", view);
        var idxObs = view.IndexOf("asp-for=\"Observaciones\"", StringComparison.Ordinal);
        var idxDetailsAntes = view.LastIndexOf("<details", idxObs, StringComparison.Ordinal);
        Assert.True(idxDetailsAntes >= 0, "Observaciones debe vivir dentro de un <details>.");

        // La card completa de Vendedor (avatar + "Vendedor asignado") ya no existe.
        Assert.DoesNotContain("Vendedor asignado", view);
    }

    [Fact]
    public void VentaPageWizardJs_EnterEnUnCampo_NoAvanzaNiEnvia()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-page-wizard.js"));
        var inicio = script.IndexOf("ventaForm.addEventListener('keydown'", StringComparison.Ordinal);
        Assert.True(inicio >= 0);
        var atajo = script[inicio..script.IndexOf("});", inicio, StringComparison.Ordinal)];

        // Solo los campos de texto: botones, <summary> y textarea conservan su Enter.
        Assert.Contains("if (event.target instanceof HTMLInputElement) event.preventDefault();", atajo);
        Assert.DoesNotContain("setActiveStep", atajo);
        Assert.DoesNotContain("requestSubmit", atajo);
    }

    [Fact]
    public void VentaCreditoEmbebidoJs_MueveElContratoARevisar_YOcultaElContinuarRepetido()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-credito-embebido.js"));

        Assert.Contains("function moverContratoARevision", script);
        Assert.Contains("data-credito-embebido-contrato-seccion", script);
        Assert.Contains("revision-credito-contrato-slot", script);
        // «Continuar» está siempre en la barra: el del fragmento se oculta.
        Assert.Contains("[data-credito-embebido-continuar-revision]')?.setAttribute('hidden', '')", script);
    }

    // KIRA-VENTAS-PAGE-REWORK-1E - pago, credito, documentacion y excepcion

    [Fact]
    public void Formulario_ConservaPanelesPagoCreditoDocumentacionYExcepcion()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        foreach (var id in new[]
        {
            "panel-tarjeta", "panel-cheque", "panel-nota-credito", "step-panel-credito",
            "panel-planes-pago", "lista-planes-pago", "configuracion-pagos-global-estado",
            "hdn-configuracion-pago-plan-id",
            "panel-verificacion-crediticia",
            "panel-resultado-verificacion", "panel-cupo-insuficiente",
            "panel-alerta-mora", "panel-documentacion-faltante", "lista-docs-faltantes",
            "btn-cargar-documentacion", "modal-documentacion", "btn-subir-documento",
            "panel-excepcion-crediticia", "hdn-aplicar-excepcion", "btn-aplicar-excepcion",
            "panel-excepcion-inactiva", "panel-excepcion-activa", "txt-excepcion-documental",
            "btn-cancelar-excepcion", "btn-confirmar-excepcion"
        })
        {
            Assert.Contains($"id=\"{id}\"", view);
        }

        Assert.Contains("asp-for=\"AplicarExcepcionDocumental\"", view);
        Assert.Contains("asp-for=\"MotivoExcepcionDocumentalCreate\"", view);
    }

    // CREDITO-VISUAL-03 — la excepción documental vive junto al bloqueante que resuelve.
    // VENTA-CREDITO-REDESIGN-VISUAL-IMPLEMENTACION-01: #credito-zona-bloqueantes/
    // #credito-zona-otras-condiciones (wrappers puramente visuales, sin consumidor JS) se
    // eliminaron al fusionar todo en "Estado del crédito" — la fila Cupo (con
    // #panel-cupo-insuficiente anidado) ahora es parte del resumen de Resultado y vive
    // antes de Documentación/Excepción, no después. Lo que este test protege (excepción
    // inmediatamente después de Documentación, gate de permiso intacto) sigue vigente.

    [Fact]
    public void Formulario_PanelExcepcionCrediticia_ViveJuntoADocumentacionFaltante()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        var idxDocumentacion = view.IndexOf("id=\"panel-documentacion-faltante\"", StringComparison.Ordinal);
        var idxExcepcion = view.IndexOf("id=\"panel-excepcion-crediticia\"", StringComparison.Ordinal);
        var idxMora = view.IndexOf("id=\"panel-alerta-mora\"", StringComparison.Ordinal);
        var idxConfiguracionCredito = view.IndexOf("id=\"panel-configuracion-credito\"", StringComparison.Ordinal);

        Assert.True(idxDocumentacion >= 0, "panel-documentacion-faltante debe existir.");
        Assert.True(idxExcepcion >= 0, "panel-excepcion-crediticia debe existir.");
        Assert.True(idxMora >= 0, "panel-alerta-mora debe existir.");
        Assert.True(idxConfiguracionCredito >= 0, "panel-configuracion-credito debe existir.");

        Assert.True(idxExcepcion > idxDocumentacion,
            "CREDITO-VISUAL-03: la excepción documental debe aparecer inmediatamente después de " +
            "Documentación faltante (junto al bloqueante que resuelve), no lejos de ella.");
        Assert.True(idxMora > idxExcepcion, "La excepción sigue viviendo antes de Mora, dentro de Estado del crédito.");
        Assert.True(idxConfiguracionCredito > idxMora, "panel-configuracion-credito sigue viniendo después de Estado del crédito.");

        // Gate de permiso server-side sigue envolviendo el panel completo (no sólo oculto por CSS).
        var idxIf = view.LastIndexOf("User.TienePermiso(\"ventas\", \"authorize\")", idxExcepcion, StringComparison.Ordinal);
        Assert.True(idxIf >= 0 && idxIf < idxExcepcion,
            "El gate @if (User.TienePermiso(\"ventas\",\"authorize\")) debe seguir envolviendo panel-excepcion-crediticia.");
    }

    [Fact]
    public void Formulario_BtnAplicarExcepcion_TieneAriaControlsYExpandedInicial()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        var idx = view.IndexOf("id=\"btn-aplicar-excepcion\"", StringComparison.Ordinal);
        Assert.True(idx >= 0, "btn-aplicar-excepcion debe existir.");
        var context = view[idx..(idx + 250)];

        Assert.Contains("aria-controls=\"panel-excepcion-activa\"", context);
        Assert.Contains("aria-expanded=\"false\"", context);
    }

    [Fact]
    public void CreditoPersonal_SeResuelveDentroDeFormaDePago()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        var paso = view.IndexOf("id=\"paso-pago\"", StringComparison.Ordinal);
        var panelPago = view.IndexOf("id=\"step-panel-pago\"", StringComparison.Ordinal);
        var panelCredito = view.IndexOf("id=\"step-panel-credito\"", StringComparison.Ordinal);
        var verificacion = view.IndexOf("id=\"panel-verificacion-crediticia\"", StringComparison.Ordinal);
        var plan = view.IndexOf("id=\"credito-embebido-contenedor\"", StringComparison.Ordinal);
        var entrega = view.IndexOf("id=\"paso-entrega\"", StringComparison.Ordinal);

        Assert.True(paso >= 0 && panelPago > paso, "La forma de pago va primero.");
        Assert.True(panelCredito > panelPago && verificacion > panelCredito && plan > verificacion, "Requisitos y cuotas van debajo de la forma de pago.");
        Assert.True(entrega > plan, "El crédito no es un paso aparte: termina antes de Entrega.");
        Assert.DoesNotContain("Clave: \"credito\"", view);
    }

    [Fact]
    public void Formulario_NoReintroduceModalLegacyNiConfirmacionExtra()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("id=\"venta-form\"", view);
        Assert.Contains("asp-action=\"@formAction\"", view);
        Assert.Contains("@Html.AntiForgeryToken()", view);
        Assert.Contains("venta-page-wizard.js", view);
        Assert.Contains("id=\"btn-confirmar\"", view);
        Assert.Contains("id=\"hdn-subtotal\"", view);
        Assert.Contains("id=\"hdn-descuento\"", view);
        Assert.Contains("id=\"hdn-iva\"", view);
        Assert.Contains("id=\"hdn-total\"", view);
        Assert.Contains("id=\"panel-documentacion-faltante\"", view);
        Assert.Contains("id=\"panel-excepcion-crediticia\"", view);
        Assert.DoesNotContain("id=\"modal-crear-venta\"", view);
        Assert.DoesNotContain("#modal-crear-venta", view);
        Assert.DoesNotContain("id=\"modal-confirmar-operacion\"", view);
        Assert.DoesNotContain("#modal-confirmar-operacion", view);
        Assert.DoesNotContain("action=\"/Venta/CreateAjax\"", view);
        Assert.DoesNotContain("CreateAjax", view);
        Assert.DoesNotContain("VentaCrearModal.submit()", view);
        Assert.DoesNotContain("btn-cerrar-modal-crear-venta", view);
        Assert.DoesNotContain("onclick=", view);
    }

    [Fact]
    public void EditView_EsPaginaWizardYConservaContratoDeEdicion()
    {
        var view = ReadComposedView("Edit_tw.cshtml");

        Assert.Contains("id=\"venta-edit-page\"", view);
        // Form compartido con action dinámica; en edición @formAction = "Edit".
        Assert.Contains("id=\"venta-form\"", view);
        Assert.Contains("asp-action=\"@formAction\"", view);
        Assert.Contains("var formAction = esEdicion ? \"Edit\" : \"Create\"", view);
        Assert.Contains("@Html.AntiForgeryToken()", view);
        Assert.Contains("asp-for=\"Id\"", view);
        Assert.Contains("asp-for=\"Estado\"", view);
        Assert.Contains("asp-for=\"RowVersion\"", view);
        Assert.Contains("id=\"venta-inicial-json\"", view);
        Assert.Contains("name=\"claveConfirmacion\"", view);
        Assert.Contains("id=\"step-panel-cliente\"", view);
        Assert.Contains("id=\"step-panel-productos\"", view);
        Assert.Contains("id=\"step-panel-pago\"", view);
        Assert.Contains("id=\"step-panel-credito\"", view);
        Assert.Contains("id=\"step-panel-envio\"", view);
        Assert.Contains("id=\"step-panel-revision\"", view);
        Assert.Contains("id=\"select-tipo-pago\"", view);
        Assert.Contains("id=\"btn-confirmar\"", view);
        Assert.Contains("asp-for=\"Observaciones\"", view);
        Assert.Contains("venta-page-wizard.js", view);
        Assert.DoesNotContain("id=\"modal-crear-venta\"", view);
        Assert.DoesNotContain("#modal-crear-venta", view);
        Assert.DoesNotContain("id=\"modal-confirmar-operacion\"", view);
        Assert.DoesNotContain("#modal-confirmar-operacion", view);
        Assert.DoesNotContain("VentaCrearModal.submit()", view);
        Assert.DoesNotContain("CreateAjax", view);
        Assert.DoesNotContain("venta-crear-modal.js", view);
        Assert.DoesNotContain("venta-modal-rework.js", view);
        Assert.DoesNotContain("<script>window.ventaInicial", view);
        Assert.DoesNotContain("onclick=", view);
    }

    [Fact]
    public void VentaCreateJs_CreditoYCuentaCorriente_RevisanAlCliente()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-create.js"));
        var esCredito = ExtractFunction(script, "function esTipoPagoCredito");
        var verificar = ExtractFunction(script, "async function verificarElegibilidadAuto");

        Assert.Contains("tipoPago === TIPO_PAGO.CreditoPersonal", esCredito);
        Assert.Contains("tipoPago === TIPO_PAGO.CuentaCorriente", esCredito);
        Assert.Contains("!esTipoPagoCredito(selectTipoPago?.value)", verificar);
    }

    private static string ExtractFunction(string script, string signature)
    {
        var start = script.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"No se encontro la funcion {signature}.");

        var nextFunction = script.IndexOf("\n    function ", start + signature.Length, StringComparison.Ordinal);
        var nextAsyncFunction = script.IndexOf("\n    async function ", start + signature.Length, StringComparison.Ordinal);
        var candidates = new[] { nextFunction, nextAsyncFunction }.Where(i => i > start).ToArray();
        var end = candidates.Length > 0 ? candidates.Min() : script.Length;

        return script[start..end];
    }
}
