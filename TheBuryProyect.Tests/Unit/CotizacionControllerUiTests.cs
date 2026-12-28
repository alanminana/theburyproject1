using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Controllers;
using TheBuryProject.Filters;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

public sealed class CotizacionControllerUiTests
{
    [Fact]
    public void CotizacionController_RequiereAutorizacionYPermisoVentasView()
    {
        Assert.Contains(
            typeof(CotizacionController).GetCustomAttributes<AuthorizeAttribute>(),
            a => a.GetType() == typeof(AuthorizeAttribute));

        var permiso = typeof(CotizacionController).GetCustomAttribute<PermisoRequeridoAttribute>();
        Assert.NotNull(permiso);
        Assert.Equal("cotizaciones", permiso.Modulo);
        Assert.Equal("view", permiso.Accion);
    }

    [Fact]
    public void Index_RetornaVistaTwSeparada()
    {
        var controller = CreateController();

        var result = controller.Index();

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("Index_tw", view.ViewName);
    }

    [Fact]
    public void Controller_NoDependeDeVentaServiceNiCajaNiStock()
    {
        var constructor = Assert.Single(typeof(CotizacionController).GetConstructors());
        var parameterTypes = constructor.GetParameters().Select(p => p.ParameterType).ToArray();

        Assert.Contains(typeof(ICotizacionService), parameterTypes);
        Assert.Contains(typeof(IProductoService), parameterTypes);
        Assert.Contains(typeof(IClienteService), parameterTypes);
        Assert.DoesNotContain(parameterTypes, t => t.Name.Contains("Venta", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(parameterTypes, t => t.Name.Contains("Caja", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(parameterTypes, t => t.Name.Contains("Stock", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("Cotizacion", "Index_tw.cshtml")]
    [InlineData("Venta", "Create_tw.cshtml")]
    [InlineData("Venta", "Edit_tw.cshtml")]
    public void VistasConElCotizador_CarganMonedaCobro_AntesDelSimulador(string carpeta, string vista)
    {
        // Etapa 2 (QA del laboratorio): «Nueva Venta» incluye el cotizador y el asistente con el bloque de moneda de cobro, pero no cargaba
        // moneda-cobro.js: el bloque quedaba oculto y la venta en efectivo no se podía cobrar en dólares billete ni en pesos y dólares.
        var html = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", carpeta, vista));

        var monedaCobro = html.IndexOf("~/js/moneda-cobro.js", StringComparison.Ordinal);
        var simulador = html.IndexOf("~/js/cotizacion-simulador.js", StringComparison.Ordinal);
        Assert.True(monedaCobro >= 0, $"{carpeta}/{vista} no carga moneda-cobro.js");
        // Edit no carga el simulador (la venta ya existe); donde está, lo usa al abrir el modal y tiene que encontrarlo cargado.
        Assert.True(simulador < 0 || simulador > monedaCobro, $"{carpeta}/{vista}: moneda-cobro.js tiene que cargar antes que cotizacion-simulador.js");
    }

    [Fact]
    public void View_ConsumeApiCotizacionYScriptPropio()
    {
        // El markup del cotizador vive en el parcial que comparten «Cotización» y «Nueva venta»; la vista sólo aporta antiforgery y assets.
        var root = FindRepoRoot();
        var partial = File.ReadAllText(Path.Combine(root, "Views", "Cotizacion", "_CotizadorForm.cshtml"));
        var view = File.ReadAllText(Path.Combine(root, "Views", "Cotizacion", "Index_tw.cshtml"));

        Assert.Contains("data-simular-url=\"@Url.Content(\"~/api/cotizacion/simular\")\"", partial);
        Assert.Contains("data-guardar-url=\"@Url.Content(\"~/api/cotizacion/guardar\")\"", partial);
        Assert.Contains("data-productos-url=\"@Url.Action(\"BuscarProductos\", \"Cotizacion\")\"", partial);
        Assert.Contains("data-clientes-url=\"@Url.Action(\"BuscarClientes\", \"Cotizacion\")\"", partial);
        Assert.Contains("~/js/cotizacion-simulador.js", view);

        var compuesta = view + "\n" + partial;
        Assert.DoesNotContain("venta-create.js", compuesta);
        Assert.DoesNotContain("asp-controller=\"Venta\"", compuesta);
    }

    [Fact]
    public void Detalles_H20_ExponeCancelacionSoloParaEmitidasConPermisoYMotivo()
    {
        var root = FindRepoRoot();
        var view = File.ReadAllText(Path.Combine(root, "Views", "Cotizacion", "Detalles_tw.cshtml"));
        var script = File.ReadAllText(Path.Combine(root, "wwwroot", "js", "cotizacion-cancelar.js"));

        Assert.Contains("Model.Estado == EstadoCotizacion.Emitida && User.TienePermiso(\"cotizaciones\", \"cancel\")", view);
        Assert.Contains("cotizacion-cancelar.js", view);
        Assert.Contains("/cancelar", view);
        Assert.Contains("required", view);
        Assert.Contains("RequestVerificationToken", script);
        Assert.Contains("motivo", script);
        // El diálogo del motivo ya es la confirmación: no se pide otra.
        Assert.Contains("<dialog id=\"cotizacion-cancelar-panel\"", view);
        Assert.DoesNotContain("confirmAction(", script);
        Assert.DoesNotContain("window.confirm", script);
    }

    [Fact]
    public void Script_PosteaCotizacionReadOnlyYNoDependeDeVentaCreate()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "cotizacion-simulador.js"));

        Assert.Contains("JSON.stringify(buildRequest())", script);
        Assert.Contains("opcionSeleccionada: state.opcionSeleccionada", script);
        Assert.Contains("urls.guardar", script);
        Assert.Contains("method: 'POST'", script);
        Assert.Contains("data-cotizacion-medio", script);
        Assert.Contains("productos: state.productos.map", script);
        Assert.DoesNotContain("venta-create", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("/api/ventas/BuscarProductos", script);
        Assert.DoesNotContain("/api/ventas/BuscarClientes", script);
    }

    [Fact]
    public void Script_PasarAVenta_PresupuestoEnDolares_ConvierteSinConfirmar_YAbreLaVenta()
    {
        // Fase 4.9 (D49, cierre): el servidor rechaza confirmar en el mismo paso un presupuesto en dólares. "Pasar a venta" lo
        // pedía siempre y en USD fallaba sin crear la venta. En dólares convierte sin confirmar y abre la venta; en pesos, igual que antes.
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "cotizacion-simulador.js"));
        var inicio = script.IndexOf("async function pasarAVenta()", StringComparison.Ordinal);
        Assert.True(inicio >= 0);
        var fin = script.IndexOf("async function completarDespues()", inicio, StringComparison.Ordinal);
        var pasarAVenta = script[inicio..fin];

        Assert.Contains("const enDolares = monedaPresupuesto() === 1;", pasarAVenta);
        Assert.Contains("? { confirmarVenta: false, facturar: false }", pasarAVenta);
        Assert.Contains("confirmarVenta: true,", pasarAVenta);
        Assert.Contains("window.location.assign(`${urls.ventaEdit}${data.ventaId}`);", pasarAVenta);
    }

    [Fact]
    public void Script_CompletarDespues_ConvierteSinConfirmar_YAbreElPagoDeLaVenta()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "cotizacion-simulador.js"));
        var inicio = script.IndexOf("async function completarDespues()", StringComparison.Ordinal);
        Assert.True(inicio >= 0);
        var cuerpo = script[inicio..script.IndexOf("\n    }", inicio, StringComparison.Ordinal)];

        Assert.Contains("confirmarVenta: false", cuerpo);
        Assert.DoesNotContain("confirmarVenta: true", cuerpo);
        Assert.Contains("?paso=pago", cuerpo);
        // Edit exige un cliente registrado: se pide antes de crear la venta.
        Assert.Contains("cliente: 'registrado'", cuerpo);
    }

    [Fact]
    public void Script_TotalACobrar_EsElDelServidor_SinSumarElEnvioOtraVez()
    {
        // El total de cada plan ya incluye armado, envío y recargo (CotizacionPagoCalculator): la barra le volvía a sumar el envío y mostraba
        // un total mayor que el que se guardaba. Comportamiento: e2e-js/cotizacion-t3.spec.js.
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "cotizacion-simulador.js"));

        Assert.Contains("texto(els.seleccionTotal, plan ? formatCurrency(plan.total) : '—');", script);
        Assert.DoesNotMatch(@"plan\.total\)?\s*\+", script);
        Assert.DoesNotMatch(@"totalBase\)?\s*\+", script);
    }

    [Fact]
    public void Script_EnviaAnticipoYNoMezclaImportePesosConPorcentajeDeRecargo()
    {
        // ML8: costoFinancieroTotal es un importe en pesos (informativo, usado aparte en el
        // desglose de Credito personal); mezclarlo en el Math.max de recargoValor infla el %
        // mostrado en la comparativa a miles de "%" para cualquier plan de Credito personal.
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "cotizacion-simulador.js"));

        Assert.Contains("anticipo:", script);
        Assert.Contains("els.anticipo", script);
        Assert.Contains("function recargoValor(plan)", script);
        Assert.DoesNotContain("plan.costoFinancieroTotal || 0));", script);
        Assert.Contains("formatearVectorCuotas", script);
        Assert.Contains("plan.saldoAFinanciar", script);
        Assert.Contains("plan.totalFinanciado", script);
        Assert.Contains("plan.fuentePorcentaje", script);
    }

    // COTIZACION-SIMULAR-GUARDAR-DIRECTO-01 (pedido explícito del usuario: Guardar y
    // Pasar a venta como una sola acción, sin modal de confirmación intermedio):
    // el modal "Guardar cotización" (resumen + confirmar) se retira por completo —
    // #cotizacion-guardar guarda directo y encadena a pasarAVenta() cuando hay un
    // cliente de sistema seleccionado (ver guardarYPasarAVenta en
    // cotizacion-simulador.js). Reemplaza a Modal_Guardar_MuestraOpcionSeleccionadaNoMejorOpcion,
    // que protegía copy de ese modal ya eliminado.
    [Fact]
    public void CotizadorForm_NoDeclaraModalGuardarPropio()
    {
        var partial = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "_CotizadorForm.cshtml"));

        Assert.DoesNotContain("id=\"modal-guardar\"", partial);
        Assert.DoesNotContain("id=\"cotizacion-guardar-confirm\"", partial);
        Assert.DoesNotContain("onclick=\"openModal('modal-guardar')\"", partial);
    }

    [Fact]
    public void Partial_UsaElVocabularioAcordado_SinPasosNiJerga()
    {
        var partial = System.Text.RegularExpressions.Regex.Replace(
            File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "_CotizadorForm.cshtml")), @"@\*.*?\*@", "",
            System.Text.RegularExpressions.RegexOptions.Singleline);

        foreach (var texto in new[] { "Cobrar ahora", "Completar después", "Guardar cotización", "Total a cobrar", "Formas de pago", "Retira en el local", "Envío a domicilio" })
            Assert.Contains(texto, partial);
        foreach (var texto in new[] { "wizard", "Dinámico por medio", "Confirmar Mi Venta", "Siguiente: Cliente", "workstation" })
            Assert.DoesNotContain(texto, partial, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Partial_IdsUnicos_YCadaEtiquetaConSuControl()
    {
        var partial = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "_CotizadorForm.cshtml"));
        string[] Valores(string patron) => System.Text.RegularExpressions.Regex.Matches(partial, patron)
            .Select(m => m.Groups[1].Value).Where(v => !v.Contains('@')).ToArray();

        var ids = Valores("\\sid=\"([^\"]+)\"");
        // El único repetido está en dos ramas excluyentes: el botón «Generar contrato» o, sin sus permisos, su marcador oculto.
        Assert.Equal(["cotizacion-credito-generar"], ids.GroupBy(i => i).Where(g => g.Count() > 1).Select(g => g.Key));
        Assert.Empty(Valores("<label[^>]*\\sfor=\"([^\"]+)\"").Except(ids));
        Assert.Empty(Valores("aria-labelledby=\"([^\"]+)\"").Except(ids));
        Assert.Empty(Valores("aria-describedby=\"([^\"]+)\"").SelectMany(v => v.Split(' ')).Except(ids));
    }

    [Fact]
    public void Barra_MuestraUnSoloTotalGrande_YElDesglosePlegado()
    {
        var barra = BarraDeAccion();

        // Manda una sola moneda: el importe en dólares nace oculto y, al mostrarse, los pesos pasan abajo (theBury.mostrarTotalUsd).
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(barra, "class=\"erp-total\""));
        Assert.Contains("<span class=\"erp-total__importe\" data-total-usd hidden></span>", barra);
        Assert.Contains("<span class=\"erp-total__importe\" data-total-pesos><span data-total-factura hidden>Se factura en pesos: </span><span id=\"cotizacion-seleccion-total-a-cobrar\"></span></span>", barra);
        Assert.Contains("<details id=\"cotizacion-desglose\" class=\"cotz-plegado\">", barra);
    }

    private static string BarraDeAccion()
    {
        var partial = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "_CotizadorForm.cshtml"));
        var inicio = partial.IndexOf("<div class=\"erp-barra-accion\">", StringComparison.Ordinal);
        var fin = partial.IndexOf("id=\"cotizacion-simular\"", StringComparison.Ordinal);
        Assert.True(inicio >= 0 && fin > inicio, "No se encontró la barra de acción.");
        return partial[inicio..fin];
    }

    [Fact]
    public void Script_RecargoYDescuentoDelPlan_SeDicenConPalabras()
    {
        // Nada se comunica solo con color ni con un signo.
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "cotizacion-simulador.js"));

        Assert.Contains("de recargo`", script);
        Assert.Contains("de descuento`", script);
        Assert.Contains("'Recargo de la forma de pago' : 'Descuento de la forma de pago'", script);
    }

    // Item 30 del lote: RequiereCliente y Crédito personal dependen del cliente —
    // antes cambiarlo no invalidaba la simulación vigente (sólo lo hacían medios/
    // descuentos/anticipo/productos).
    [Fact]
    public void Script_CambioDeClienteInvalidaLaSimulacion()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "cotizacion-simulador.js"));

        var inicio = script.IndexOf("function setCliente(", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "No se encontró la función setCliente en cotizacion-simulador.js");
        var fin = script.IndexOf("\n    async function buscarClientes", StringComparison.Ordinal);
        Assert.True(fin > inicio, "No se pudo delimitar el cuerpo de setCliente");
        var cuerpo = script[inicio..fin];

        Assert.Contains("invalidarSimulacion()", cuerpo);
    }

    // Hooks protegidos por contrato (no renombrar/eliminar): selección de fila,
    // mejor opción global y el payload real de guardado.
    [Fact]
    public void Script_HooksDeSeleccionYGuardadoIntactos()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "cotizacion-simulador.js"));

        Assert.Contains("tr.dataset.cotizacionOpcionKey = key;", script);
        Assert.Contains("classList.toggle('selected'", script);
        Assert.Contains("let bestKey = null, bestTotal = Infinity;", script);
        Assert.Contains("opcionSeleccionada: state.opcionSeleccionada", script);
        Assert.Contains("simulacion: buildRequest()", script);
        Assert.Contains("classList.add('parent')", script);
        Assert.Contains("classList.add('detail')", script);
    }

    [Fact]
    public void Avisos_VivenEnLaBarraDeAccion_YSeAnuncian()
    {
        var barra = BarraDeAccion();

        // Lo que pasó al tocar un botón se dice al lado de ese botón, y también a quien usa lector de pantalla.
        Assert.Contains("aria-live=\"polite\"><div id=\"cotizacion-feedback\"", barra);
        Assert.Matches("id=\"cotizacion-bloqueos\"[^>]*role=\"alert\" tabindex=\"-1\"", barra);
    }

    [Fact]
    public void Barra_TieneUnaSolaAccionPrincipal_CobrarAhora()
    {
        var barra = BarraDeAccion();

        // Con permiso para cobrar, «Cobrar ahora»; sin él queda sin mostrar y la principal es guardar.
        Assert.Contains("id=\"cotizacion-continuar\" type=\"button\" class=\"btn-erp-primary @(puedeCobrar ? \"\" : \"hidden\")\"", barra);
        Assert.Contains("id=\"btn-cotizar-siguiente\" type=\"button\" class=\"@(puedeCobrar ? \"btn-erp-secondary\" : \"btn-erp-primary\")\"", barra);

        var partial = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "_CotizadorForm.cshtml"));
        Assert.Contains("id=\"cotizacion-guardar\" type=\"button\" class=\"@(puedeCobrar || enVenta ? \"btn-erp-secondary\" : \"btn-erp-primary\")\"", partial);
        Assert.DoesNotContain("cotizacion-continuar-wizard", partial);
        // El cálculo es automático: el disparador queda sin dibujar.
        Assert.Contains("id=\"cotizacion-simular\" type=\"button\" hidden", partial);
    }

    [Fact]
    public void DescuentoPorLinea_UnCampoVisibleConSelector()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "cotizacion-simulador.js"));

        // Un solo campo visible con selector % / $, pero los DOS <input> existen: el valor del otro modo no se pierde.
        Assert.Contains("data-cotizacion-dto-modo=\"pct\"", script);
        Assert.Contains("data-cotizacion-dto-modo=\"importe\"", script);
        Assert.Contains("data-cotizacion-desc-pct-index=", script);
        Assert.Contains("data-cotizacion-desc-importe-index=", script);
    }

    [Fact]
    public void Desglose_MuestraElDescuentoSoloSiHayUno()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "cotizacion-simulador.js"));

        Assert.Contains("const hayDescuento = Number(s.descuentoTotal) > 0;", script);
        Assert.Contains("mostrarSi(els.segDescuento, hayDescuento);", script);
    }

    [Fact]
    public void ClienteSeleccionado_NombreSinDniDuplicado()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "cotizacion-simulador.js"));

        // Antes: cliente.display (que ya trae "Apellido, Nombre - DNI: ...") se
        // usaba como nombre Y el DNI se repetía debajo — el sufijo empujaba el
        // truncamiento del nombre. Ahora arma "Apellido, Nombre" desde los campos
        // sueltos que ya vienen en el payload de BuscarClientes.
        Assert.Contains("`${cliente.apellido}, ${cliente.nombre}`", script);
        Assert.Contains("function formatDocumento(value)", script);

        // La acción de cambiar el cliente tiene texto visible, no sólo un ícono.
        var partial = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "_CotizadorForm.cshtml"));
        Assert.Contains("id=\"cotizacion-limpiar-cliente\"", partial);
        var botonCambiar = partial.IndexOf("id=\"cotizacion-limpiar-cliente\"", StringComparison.Ordinal);
        Assert.Contains("Cambiar", partial[botonCambiar..(botonCambiar + 400)]);
    }

    [Fact]
    public void FormasDePago_CadaUnaConSuCasillaYSuOrden()
    {
        var root = FindRepoRoot();
        var partial = File.ReadAllText(Path.Combine(root, "Views", "Cotizacion", "_CotizadorForm.cshtml"));
        var script = File.ReadAllText(Path.Combine(root, "wwwroot", "js", "cotizacion-simulador.js"));

        // Campo de la simulación y número de CotizacionMedioPagoTipo, que es la clave del orden guardado en el navegador.
        foreach (var (campo, medio) in new[]
        {
            ("incluirEfectivo", CotizacionMedioPagoTipo.Efectivo), ("incluirTransferencia", CotizacionMedioPagoTipo.Transferencia),
            ("incluirTarjetaCredito", CotizacionMedioPagoTipo.TarjetaCredito), ("incluirTarjetaDebito", CotizacionMedioPagoTipo.TarjetaDebito),
            ("incluirMercadoPago", CotizacionMedioPagoTipo.MercadoPago), ("incluirCreditoPersonal", CotizacionMedioPagoTipo.CreditoPersonal)
        })
            Assert.Matches($"\\(\"{campo}\", \"[^\"]+\", {(int)medio}\\)", partial);

        // Se ordena con botones (teclado y pantalla táctil incluidos), no arrastrando.
        Assert.Contains("data-cotizacion-medio-mover=\"-1\"", partial);
        Assert.Contains("data-cotizacion-medio-mover=\"1\"", partial);
        Assert.Contains("'cotizacion.ordenMedios.v1'", script);
    }

    [Fact]
    public void NuevaVenta_MuestraSoloElCotizador_YElFormularioPorPasosSoloAlVolverConErrores()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Create_tw.cshtml"));

        Assert.Contains("var porPasos = !ViewData.ModelState.IsValid || !conCotizador;", view);
        var porPasos = view.IndexOf("@if (porPasos)", StringComparison.Ordinal);
        var normal = view.IndexOf("\nelse", porPasos, StringComparison.Ordinal);
        var asistente = view.IndexOf("_VentaWizardForm", porPasos, StringComparison.Ordinal);
        Assert.InRange(asistente, porPasos, normal);
        Assert.InRange(view.IndexOf("~/Views/Cotizacion/_CotizadorForm.cshtml", StringComparison.Ordinal), normal, view.Length);
        Assert.Equal(asistente, view.LastIndexOf("_VentaWizardForm", StringComparison.Ordinal));
    }

    [Fact]
    public void Layout_TieneAccesoSeparadoACotizacion()
    {
        var layout = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Shared", "_Layout.cshtml"));

        // El menú sale de NavegacionModulos: Cotización se alcanza desde las pestañas de Ventas, sin entrada propia.
        Assert.Contains("NavegacionModulos.Menu(User", layout);
        Assert.DoesNotContain("asp-controller=\"Cotizacion\"", layout);
        Assert.DoesNotContain("venta-create", layout, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DetallesView_ContieneBotonConversionYScriptConversion()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "Detalles_tw.cshtml"));

        Assert.Contains("cotizacion-btn-convertir", view);
        Assert.Contains("data-cotizacion-conversion", view);
        Assert.Contains("data-preview-url=", view);
        Assert.Contains("data-convertir-url=", view);
        Assert.Contains("data-clientes-url=", view);
        Assert.Contains("data-venta-edit-url=", view);
        Assert.Contains("~/js/cotizacion-conversion.js", view);
        Assert.Contains("cotizacion-conversion-modal", view);
        Assert.Contains("cotizacion-btn-confirmar-conversion", view);
        Assert.DoesNotContain("venta-create.js", view);
        Assert.DoesNotContain("asp-controller=\"Venta\"", view);
    }

    [Fact]
    public void DetallesView_BotonConvertir_VerificaPermisoConvert()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "Detalles_tw.cshtml"));

        Assert.Contains("TienePermiso(\"cotizaciones\", \"convert\")", view);
    }

    [Fact]
    public void DetallesView_ExplicaPorQueNoSePuedePasarAVenta()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "Detalles_tw.cshtml"));

        Assert.Contains("CotizacionEstadoUi.Texto(Model.Estado", view);
        Assert.Contains("Ver la venta @(Model.NumeroVentaConvertida", view);
        Assert.Contains("Está cancelada: no se puede pasar a venta.", view);
        Assert.Contains("ya no se puede pasar a venta.", view);
        Assert.Contains("Tu usuario no puede pasar cotizaciones a venta.", view);
        // Vencida según la fecha, aunque la corrida diaria todavía no la haya marcado: la conversión la rechazaría.
        Assert.Contains("var puedeConvertir = emitida && !vencida && tienePermisoConvertir;", view);
    }

    [Fact]
    public void ScriptConversion_NoDependeDeVentaCreateNiApiVentas()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "cotizacion-conversion.js"));

        Assert.Contains("data-cotizacion-conversion", script);
        Assert.Contains("urls.preview", script);
        Assert.Contains("urls.convertir", script);
        Assert.Contains("urls.ventaEdit", script);
        Assert.Contains("clienteFaltante", script);
        Assert.Contains("usarPrecioCotizado", script);
        Assert.Contains("confirmarAdvertencias", script);
        Assert.Contains("clienteIdOverride", script);
        Assert.DoesNotContain("venta-create", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("/api/ventas/", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("VentaService", script, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ScriptConversion_UsaTextContentParaDatosExternos()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "cotizacion-conversion.js"));

        // Verificar que los datos del servidor se aplican via textContent (no via string interpolacion insegura)
        Assert.Contains("li.textContent = texto", script);
        Assert.Contains("clearChildren", script);
        Assert.Contains("appendItems", script);
        // Un solo formateador de dólares para todo el sistema.
        Assert.Matches(@"formatUsd[^}]*} = window\.TheBury;", script);
        Assert.DoesNotContain("Intl.NumberFormat", script);
    }

    [Fact]
    public async Task Imprimir_CotizacionExistente_DevuelveVistaImprimir_tw()
    {
        var controller = CreateController();

        var result = await controller.Imprimir(42);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("Imprimir_tw", view.ViewName);
        var model = Assert.IsType<CotizacionResultado>(view.Model);
        Assert.Equal(42, model.Id);
    }

    [Fact]
    public async Task Imprimir_CotizacionInexistente_DevuelveNotFound()
    {
        var controller = new CotizacionController(
            new StubCotizacionServiceVacio(), new StubNullPdfService(), new StubProductoService(), new StubClienteService(),
            NullLogger<CotizacionController>.Instance);

        var result = await controller.Imprimir(999);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public void ImprimirView_ContieneBotonImprimirYWindowPrint()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "Imprimir_tw.cshtml"));

        // D-05: sin handlers inline (CSP); csp-actions.js ejecuta window.print() por data-action. «Volver» es un enlace: la vista se
        // abre en una pestaña nueva, donde history.back() no hace nada.
        Assert.Contains("data-action=\"print\"", view);
        Assert.Contains("Imprimir", view);
        Assert.Contains("\"Detalles\", \"Cotizacion\"", view);
        Assert.DoesNotContain("history-back", view);
        Assert.DoesNotContain("onclick=", view);
    }

    [Fact]
    public void ImprimirView_TieneLayoutNullYNoDependeDeLayout()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "Imprimir_tw.cshtml"));

        Assert.Contains("Layout = null", view);
        Assert.DoesNotContain("_Layout", view);
    }

    [Fact]
    public void ImprimirView_NoContieneBotonesOperativos()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "Imprimir_tw.cshtml"));

        Assert.DoesNotContain("btn-convertir", view, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("btn-cancelar", view, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("asp-action", view, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CotizacionConversion", view, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ImprimirView_ContieneDisclaimerDeCotizacion()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "Imprimir_tw.cshtml"));

        Assert.Contains("sujeta a disponibilidad", view);
        Assert.Contains("Descargar PDF", view);
    }

    [Fact]
    public void ImprimirView_UsaModeloCotizacionResultado()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "Imprimir_tw.cshtml"));

        Assert.Contains("@model CotizacionResultado", view);
        Assert.Contains("Model.Numero", view);
        Assert.Contains("Model.Detalles", view);
        Assert.Contains("Model.TotalBase", view);
    }

    [Fact]
    public void DetallesView_ContieneEnlaceImprimir()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", "Detalles_tw.cshtml"));

        Assert.Contains("Imprimir", view);
        Assert.Contains("\"Imprimir\", \"Cotizacion\"", view);
        Assert.Contains("target=\"_blank\"", view);
    }

    private static CotizacionController CreateController() =>
        new(new StubCotizacionService(), new StubNullPdfService(), new StubProductoService(), new StubClienteService(), NullLogger<CotizacionController>.Instance);

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "TheBuryProyect.csproj")))
        {
            dir = Directory.GetParent(dir)?.FullName;
        }

        return dir ?? throw new DirectoryNotFoundException("No se encontro la raiz del repo.");
    }

    private sealed class StubProductoService : IProductoService
    {
        public Task<IEnumerable<Producto>> GetAllAsync() => Task.FromResult<IEnumerable<Producto>>(Array.Empty<Producto>());
        public Task<Producto?> GetByIdAsync(int id) => Task.FromResult<Producto?>(null);
        public Task<Producto?> GetByIdParaHistorialAsync(int id) => Task.FromResult<Producto?>(null);
        public Task<IEnumerable<Producto>> GetByCategoriaAsync(int categoriaId) => Task.FromResult<IEnumerable<Producto>>(Array.Empty<Producto>());
        public Task<IEnumerable<Producto>> GetByMarcaAsync(int marcaId) => Task.FromResult<IEnumerable<Producto>>(Array.Empty<Producto>());
        public Task<IEnumerable<Producto>> GetProductosConStockBajoAsync() => Task.FromResult<IEnumerable<Producto>>(Array.Empty<Producto>());
        public Task<Producto> CreateAsync(Producto producto) => Task.FromResult(producto);
        public Task<Producto> UpdateAsync(Producto producto) => Task.FromResult(producto);
        public Task<bool> DeleteAsync(int id) => Task.FromResult(false);
        public Task ResolverIvaVentaAsync(Producto producto) => Task.CompletedTask;
        public Task<IEnumerable<Producto>> SearchAsync(string? searchTerm = null, int? categoriaId = null, int? marcaId = null, bool stockBajo = false, bool soloActivos = false, string? orderBy = null, string? orderDirection = "asc") => Task.FromResult<IEnumerable<Producto>>(Array.Empty<Producto>());
        public Task<List<int>> SearchIdsAsync(string? searchTerm = null, int? categoriaId = null, int? marcaId = null, bool stockBajo = false, bool soloActivos = false) => Task.FromResult(new List<int>());
        public Task<IEnumerable<ProductoVentaDto>> BuscarParaVentaAsync(string term, int take = 20, int? categoriaId = null, int? marcaId = null, bool soloConStock = true, decimal? precioMin = null, decimal? precioMax = null) => Task.FromResult<IEnumerable<ProductoVentaDto>>(Array.Empty<ProductoVentaDto>());
        public Task<ProductoPrecioVentaResultado?> ObtenerPrecioVigenteParaVentaAsync(int productoId) => Task.FromResult<ProductoPrecioVentaResultado?>(null);
        public Task<Producto> ActualizarStockAsync(int id, decimal cantidad) => Task.FromResult(new Producto { Id = id });
        public Task<Producto> ActualizarComisionAsync(int id, decimal porcentaje) => Task.FromResult(new Producto { Id = id });
        public Task<bool> ToggleDestacadoAsync(int id) => Task.FromResult(false);
        public Task CambiarTrazabilidadIndividualAsync(int productoId, bool requiereTrazabilidad) => Task.CompletedTask;
        public Task<bool> ExistsCodigoAsync(string codigo, int? excludeId = null) => Task.FromResult(false);
    }

    private sealed class StubCotizacionServiceVacio : ICotizacionService
    {
        public Task<CotizacionResultado> CrearAsync(CotizacionCrearRequest request, string usuario, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CotizacionResultado());

        public Task<CotizacionResultado?> ObtenerAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult<CotizacionResultado?>(null);

        public Task<CotizacionListadoResultado> ListarAsync(CotizacionFiltros filtros, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CotizacionListadoResultado());

        public Task<CotizacionCancelacionResultado> CancelarAsync(int id, CotizacionCancelacionRequest request, string usuario, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CotizacionCancelacionResultado { CotizacionId = id });

        public Task<CotizacionVencimientoResultado> VencerEmitidasAsync(DateTime fechaReferenciaUtc, string usuario, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CotizacionVencimientoResultado());
    }

    private sealed class StubCotizacionService : ICotizacionService
    {
        public Task<CotizacionResultado> CrearAsync(CotizacionCrearRequest request, string usuario, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CotizacionResultado { Id = 1, Numero = "COT-TEST" });

        public Task<CotizacionResultado?> ObtenerAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult<CotizacionResultado?>(new CotizacionResultado { Id = id, Numero = "COT-TEST" });

        public Task<CotizacionListadoResultado> ListarAsync(CotizacionFiltros filtros, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CotizacionListadoResultado());

        public Task<CotizacionCancelacionResultado> CancelarAsync(int id, CotizacionCancelacionRequest request, string usuario, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CotizacionCancelacionResultado { Exitoso = true, CotizacionId = id });

        public Task<CotizacionVencimientoResultado> VencerEmitidasAsync(DateTime fechaReferenciaUtc, string usuario, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CotizacionVencimientoResultado { Exitoso = true });
    }

    private sealed class StubClienteService : IClienteService
    {
        public Task<IEnumerable<Cliente>> GetAllAsync() => Task.FromResult<IEnumerable<Cliente>>(Array.Empty<Cliente>());
        public Task<Cliente?> GetByIdAsync(int id) => Task.FromResult<Cliente?>(null);
        public Task<Cliente> CreateAsync(Cliente cliente) => Task.FromResult(cliente);
        public Task<Cliente> UpdateAsync(Cliente cliente) => Task.FromResult(cliente);
        public Task CorregirUbicacionAsync(Cliente cliente) => Task.CompletedTask;
        public Task<bool> DeleteAsync(int id) => Task.FromResult(false);
        public Task<string?> ObtenerMotivoBloqueoBajaAsync(int id) => Task.FromResult<string?>(null);
        public Task<IEnumerable<Cliente>> SearchAsync(string? searchTerm = null, string? tipoDocumento = null, bool? soloActivos = null, bool? conCreditosActivos = null, decimal? puntajeMinimo = null, string? orderBy = null, string? orderDirection = null, string? nivelRiesgo = null) => Task.FromResult<IEnumerable<Cliente>>(Array.Empty<Cliente>());
        public Task<(List<Cliente> Items, int Total, int PageNumber)> SearchPagedAsync(string? searchTerm = null, string? tipoDocumento = null, bool? soloActivos = null, bool? conCreditosActivos = null, decimal? puntajeMinimo = null, string? nivelRiesgo = null, string? orderBy = null, string? orderDirection = null, int page = 1, int pageSize = 25) => Task.FromResult((new List<Cliente>(), 0, 1));
        public Task<bool> ExisteDocumentoAsync(string tipoDocumento, string numeroDocumento, int? excludeId = null) => Task.FromResult(false);
        public Task<IReadOnlyDictionary<int, IReadOnlyList<Cliente>>> BuscarPosiblesDuplicadosAsync(IReadOnlyCollection<int> clienteIds) => Task.FromResult<IReadOnlyDictionary<int, IReadOnlyList<Cliente>>>(new Dictionary<int, IReadOnlyList<Cliente>>());
        public Task<Cliente?> GetByDocumentoAsync(string tipoDocumento, string numeroDocumento) => Task.FromResult<Cliente?>(null);
        public Task ActualizarPuntajeRiesgoAsync(int clienteId, decimal nuevoPuntaje, string motivo) => Task.CompletedTask;
        public Task<bool> AsignarNivelCreditoManualAsync(int clienteId, int nivel, string motivo, string usuario) => Task.FromResult(false);
        public Task<bool> LimpiarNivelCreditoManualAsync(int clienteId, string motivo, string usuario) => Task.FromResult(false);
        public Task<List<ClientePuntajeHistorialItemViewModel>> GetHistorialPuntajeAsync(int clienteId, int top = 5) => Task.FromResult(new List<ClientePuntajeHistorialItemViewModel>());
    }

    private sealed class StubNullPdfService : ICotizacionPdfService
    {
        public byte[] Generar(CotizacionResultado cotizacion) => Array.Empty<byte>();
        public byte[] Generar(CotizacionResultado cotizacion, bool incluirDescuentos) => Generar(cotizacion);
    }
}
