/**
 * venta-create.js
 * Completar o editar una venta (_VentaWizardForm.cshtml), y alta que el servidor devolvió con errores:
 *  - Búsqueda de clientes (autocomplete)
 *  - Búsqueda de productos con filtros avanzados
 *  - Gestión de detalles (agregar/eliminar filas)
 *  - Cálculo de totales (backend)
 *  - Paneles dinámicos según tipo de pago (Tarjeta / Cheque / Crédito Personal)
 *  - Verificación crediticia
 *  - Cálculo de cuotas de tarjeta
 */
(function () {
    'use strict';

    // Nueva venta también carga este archivo, pero solo muestra el formulario cuando el servidor lo devuelve con errores.
    if (!document.getElementById('tbody-detalles')) return;

    const theBury = window.TheBury || {};

    // ── State ──────────────────────────────────────────────────────────
    const detalles = [];         // { productoId, codigo, nombre, cantidad, precioUnitario, descuento, subtotal, stock, requiereNumeroSerie, productoUnidadId, productoUnidadLabel }
    let clienteSeleccionado = null;  // { id, nombre, apellido, tipoDocumento, numeroDocumento }
    let tarjetaInfoCache = [];   // from /api/ventas/GetTarjetasActivas
    let creditoCupoDisponible = null;
    let debounceTimer = null;
    let reintentandoSubmitConDatosTarjeta = false;
    // Doble envío: se fija ANTES de dejar pasar el envío real, así que un segundo clic o Enter mientras el navegador todavía no
    // terminó de navegar no inicia una segunda petición. Si el servidor vuelve a mostrar la página, arranca de nuevo.
    let submitFinalEnCurso = false;
    let productoActualUnidadesEnStock = 0;
    let productoActualStockSinIdentificar = 0;
    let productoActualRequiereNumeroSerie = false;
    let recargoDebitoPreview = null;
    let limiteCuotasExistente = null;
    let cuotasLimitadasPorReglaExistente = false;
    let planesDisponibles = [];
    let ultimoResultadoTotales = null;

    // Precios globales de envío y armado (Configuración → Envíos y armados). Sólo para mostrar
    // importes en vivo: el servidor vuelve a resolver el precio al previsualizar y al guardar.
    const serviciosVenta = (function () {
        try {
            const raw = document.getElementById('venta-servicios-json')?.value;
            return raw ? JSON.parse(raw) : [];
        } catch {
            return [];
        }
    })();
    const armadosDisponibles = serviciosVenta.filter(s => !s.envio);
    const ARMADO_CAJA_CERRADA = 'caja-cerrada';
    let configuracionPagosGlobal = null;
    let configuracionPagosGlobalDisponible = false;
    const condicionesProductoCache = new Map();
    // H4-E2: notas de crédito vigentes del cliente elegido (se declara arriba: se lee desde el resumen).
    let notasCreditoCliente = [];

    // TipoPago enum integer values (must match Models/Enums/TipoPago.cs)
    const TIPO_PAGO = {
        Efectivo: '0',
        Transferencia: '1',
        TarjetaDebito: '2',
        TarjetaCredito: '3',
        Cheque: '4',
        CreditoPersonal: '5',
        MercadoPago: '6',
        CuentaCorriente: '7',
        Tarjeta: '8',
        NotaCredito: '9'
    };

    // Si el medio anterior era Efectivo/Transferencia (llevan ajuste de plan de 1 pago): ver onTipoPagoChange.
    let tipoPagoUnPagoPrevio = false;

    const TIPO_CUOTA_TARJETA = {
        SinInteres: 0,
        ConInteres: 1
    };

    // TipoTarjeta enum integer values (must match Models/Enums/TipoTarjeta.cs)
    const TIPO_TARJETA = {
        Debito: '0',
        Credito: '1'
    };

    // ── DOM refs ───────────────────────────────────────────────────────
    const $ = (sel) => document.querySelector(sel);
    const inputBuscarCliente = $('#input-buscar-cliente');
    const dropdownClientes = $('#dropdown-clientes');
    const hdnClienteId = $('#hdn-cliente-id');
    const infoCliente = $('#info-cliente');
    const infoClienteNombre = $('#info-cliente-nombre');
    const infoClienteDoc = $('#info-cliente-doc');
    const btnLimpiarCliente = $('#btn-limpiar-cliente');

    const inputBuscarProducto = $('#input-buscar-producto');
    const dropdownProductos = $('#dropdown-productos');
    const panelAgregarProducto = $('#panel-agregar-producto');
    const txtProductoSeleccionado = $('#txt-producto-seleccionado');
    const hdnProductoId = $('#hdn-producto-id');
    const hdnProductoCodigo = $('#hdn-producto-codigo');
    const hdnProductoPrecio = $('#hdn-producto-precio');
    const hdnProductoStock = $('#hdn-producto-stock');
    const hdnProductoRequiereNumeroSerie = $('#hdn-producto-requiere-numero-serie');
    const txtCantidad = $('#txt-cantidad');
    const txtDescuentoItem = $('#txt-descuento-item');
    // DESCUENTO-PERMISO-01: sin ventas.discount el servidor no renderiza el control ni los porcentajes
    // persistidos. Fail-closed: sólo 'true' habilita la UI de descuentos (el servidor decide igual).
    const puedeDescuentos = document.getElementById('venta-form')?.dataset.puedeDescuentos === 'true';
    const panelSelectorUnidad = $('#panel-selector-unidad');
    const selectProductoUnidad = $('#select-producto-unidad');
    const productoUnidadError = $('#producto-unidad-error');
    const productoUnidadElegida = $('#producto-unidad-elegida');
    const avisoSinUnidades = $('#aviso-sin-unidades');
    const linkGestionarUnidades = $('#link-gestionar-unidades');
    const stockError = $('#stock-error');
    const advertenciaStockSinIdentificar = $('#advertencia-stock-sin-identificar');
    const btnAgregarProducto = $('#btn-agregar-producto');
    const panelOrigenStock = $('#panel-origen-stock');
    const radioOrigenNoTrazado = $('#radio-origen-no-trazado');
    const radioOrigenUnidad = $('#radio-origen-unidad');
    const badgeStockNoTrazado = $('#badge-stock-no-trazado');
    const badgeUnidadesEnStock = $('#badge-unidades-en-stock');
    const origenStockError = $('#origen-stock-error');
    const tbodyDetalles = $('#tbody-detalles');
    const detallesVacio = $('#detalles-vacio');
    const detallesHiddenInputs = $('#detalles-hidden-inputs');

    const selectTipoPago = $('#select-tipo-pago');
    const panelTarjeta = $('#panel-tarjeta');
    const panelCheque = $('#panel-cheque');
    const panelNotaCredito = $('#panel-nota-credito');
    const selectNotaCredito = $('#select-nota-credito');
    const avisoNotaCredito = $('#nota-credito-aviso');
    const panelCredito = $('#step-panel-credito');
    const campoCuotasTarjeta = $('#campo-cuotas-tarjeta');
    const selectTarjeta = $('#select-tarjeta');
    const selectCuotasTarjeta = $('#select-cuotas-tarjeta');
    const panelTarjetaResumen = $('#panel-tarjeta-resumen');
    const panelAvisoCuotasSinInteres = $('#panel-aviso-cuotas-sin-interes');
    const hdnTarjetaNombre = $('#hdn-tarjeta-nombre');
    const hdnTarjetaTipo = $('#hdn-tarjeta-tipo');
    const hdnConfiguracionPagoPlanId = $('#hdn-configuracion-pago-plan-id');
    // Edición: plan de pago ya guardado en la venta (lo emite el servidor en el hidden). Los reseteos del
    // selector de planes lo borran del hidden, así que se recuerda acá y se reaplica una sola vez cuando
    // se dibujan los planes, hasta que el operador elija otra tarjeta u otro plan.
    let planGuardadoPendiente = hdnConfiguracionPagoPlanId?.value || '';
    // Medio y tarjeta con los que se guardó ese plan: el cálculo de totales solo lo usa mientras sigan siendo los mismos.
    const tipoPagoDelPlanGuardado = selectTipoPago?.value || '';
    const tarjetaDelPlanGuardado = selectTarjeta?.value || '';
    const estadoConfiguracionPagosGlobal = $('#configuracion-pagos-global-estado');

    const panelPlanesPago = $('#panel-planes-pago');
    const listaPlanesPago = $('#lista-planes-pago');

    const filtroCategoria = $('#filtro-categoria');
    const filtroMarca = $('#filtro-marca');
    const filtroPrecioMin = $('#filtro-precio-min');
    const filtroPrecioMax = $('#filtro-precio-max');
    const filtroSoloStock = $('#filtro-solo-stock');
    const feedbackSlot = $('#venta-create-feedback-slot');
    const btnDescartarProducto = $('#btn-descartar-producto');
    const btnImprimirBorrador = $('#btn-imprimir-borrador');
    const btnIrDocumentacion = $('#btn-ir-documentacion');
    const heroCliente = $('#hero-cliente');
    const heroTipoPago = $('#hero-tipo-pago');

    // Totals
    const totalSubtotal = $('#total-subtotal');
    const totalDescuento = $('#total-descuento');
    const totalIva = $('#total-iva');
    const totalFinal = $('#total-final');
    const hdnSubtotal = $('#hdn-subtotal');
    // Descuento sobre el total: solo lo tiene quien puede aplicar descuentos (ventas.discount).
    const campoDescuentoGeneral = $('#txt-descuento-general');
    const hdnIva = $('#hdn-iva');
    const hdnTotal = $('#hdn-total');

    // ── Helpers ────────────────────────────────────────────────────────
    const formatCurrency = theBury.formatCurrency;

    function show(el) { el?.classList.remove('hidden'); }
    function hide(el) { el?.classList.add('hidden'); }

    function formatPercent(value) {
        return new Intl.NumberFormat('es-AR', {
            maximumFractionDigits: 2
        }).format(Math.abs(Number(value) || 0));
    }

    function formatRecargoDebitoPreview(recargo) {
        return `${formatCurrency(recargo.monto)} (${formatPercent(recargo.porcentaje)}%)`;
    }

    // Avisos sobre los botones, visibles en cualquier paso. Un error se queda hasta que se corrige o llega otro aviso.
    let feedbackTimer = null;

    function clearFeedback() {
        if (!feedbackSlot) return;
        window.clearTimeout(feedbackTimer);
        feedbackSlot.replaceChildren();
    }

    function showFeedback(message, tone) {
        if (!feedbackSlot || !message) return;

        const typeMap = {
            info:    { cls: 'alert-erp-info',    icon: 'info',    role: 'status' },
            warning: { cls: 'alert-erp-warning', icon: 'warning', role: 'alert' },
            error:   { cls: 'alert-erp-error',   icon: 'error',   role: 'alert' }
        };
        const v = typeMap[tone] || typeMap.info;
        const aviso = document.createElement('p');
        aviso.className = `alert-erp ${v.cls}`;
        aviso.setAttribute('role', v.role);
        const icono = document.createElement('span');
        icono.className = 'material-symbols-outlined';
        icono.setAttribute('aria-hidden', 'true');
        icono.textContent = v.icon;
        const texto = document.createElement('span');
        texto.textContent = message;
        aviso.append(icono, texto);

        clearFeedback();
        feedbackSlot.replaceChildren(aviso);
        if (v === typeMap.info) feedbackTimer = window.setTimeout(clearFeedback, 6000);
    }

    function parseBool(value) {
        return value === true || value === 'true' || value === 'True' || value === '1';
    }

    function esc(value) {
        return String(value ?? '')
            .replaceAll('&', '&amp;')
            .replaceAll('<', '&lt;')
            .replaceAll('>', '&gt;')
            .replaceAll('"', '&quot;')
            .replaceAll("'", '&#39;');
    }

    function formatearUnidadDisponible(unidad) {
        const partes = [unidad.codigoInternoUnidad || unidad.CodigoInternoUnidad];
        const serie = unidad.numeroSerie || unidad.NumeroSerie;
        const ubicacion = unidad.ubicacionActual || unidad.UbicacionActual;

        if (serie) partes.push(`Serie: ${serie}`);
        if (ubicacion) partes.push(ubicacion);

        return partes.filter(Boolean).join(' - ');
    }

    function unidadesSeleccionadasExcepto(productoUnidadId, exceptIndex = -1) {
        return detalles.some((d, index) =>
            index !== exceptIndex &&
            d.productoUnidadId != null &&
            Number(d.productoUnidadId) === Number(productoUnidadId));
    }

    function limpiarOrigenStock() {
        hide(panelOrigenStock);
        if (radioOrigenNoTrazado) {
            radioOrigenNoTrazado.checked = false;
            radioOrigenNoTrazado.disabled = false;
        }
        if (radioOrigenUnidad) radioOrigenUnidad.checked = false;
        if (badgeStockNoTrazado) badgeStockNoTrazado.textContent = '';
        if (badgeUnidadesEnStock) badgeUnidadesEnStock.textContent = '';
        if (origenStockError) { origenStockError.textContent = ''; hide(origenStockError); }
    }

    // En celular el select nativo corta el texto de la unidad elegida: se repite completo debajo (H-QA02-3).
    function mostrarUnidadElegida() {
        if (!productoUnidadElegida) return;
        const opcion = selectProductoUnidad?.value ? selectProductoUnidad.selectedOptions?.[0] : null;
        const texto = opcion ? (opcion.dataset?.label || opcion.textContent?.trim() || '') : '';
        productoUnidadElegida.textContent = texto ? `Unidad elegida: ${texto}` : '';
        if (texto) show(productoUnidadElegida); else hide(productoUnidadElegida);
    }

    function limpiarSelectorUnidad() {
        if (selectProductoUnidad) {
            selectProductoUnidad.replaceChildren(new Option('Elegí una unidad', ''));
            selectProductoUnidad.disabled = false;
        }
        mostrarUnidadElegida();
        if (productoUnidadError) {
            productoUnidadError.textContent = '';
            hide(productoUnidadError);
        }
        if (avisoSinUnidades) hide(avisoSinUnidades);
        hide(panelSelectorUnidad);
    }

    function configurarOrigenStockProducto(requiereNumeroSerie, unidadesEnStock, stockNoTrazado) {
        limpiarOrigenStock();
        limpiarSelectorUnidad();

        if (requiereNumeroSerie) {
            // Modo estricto: solo unidad física, cantidad bloqueada en 1
            actualizarCantidadSegunOrigen();
            cargarUnidadesDisponibles(parseInt(hdnProductoId?.value));
            return;
        }

        if (unidadesEnStock <= 0) {
            // Flexible sin unidades físicas: venta directa desde stock no trazado
            // No se muestra selector de origen
            return;
        }

        // Flexible con unidades físicas: mostrar selector de origen
        show(panelOrigenStock);

        const stockNegativo = stockNoTrazado < 0;
        if (badgeStockNoTrazado) {
            badgeStockNoTrazado.textContent = stockNegativo
                ? '(no disponible: revisar conciliación)'
                : `(${stockNoTrazado})`;
        }
        if (badgeUnidadesEnStock) badgeUnidadesEnStock.textContent = `(${unidadesEnStock})`;

        // Cuando stockNoTrazado negativo: deshabilitar la opción no-trazado
        if (radioOrigenNoTrazado) {
            radioOrigenNoTrazado.disabled = stockNegativo;
        }

        // Default: stock no trazado si hay disponible y positivo, sino forzar unidad
        if (stockNoTrazado > 0) {
            if (radioOrigenNoTrazado) radioOrigenNoTrazado.checked = true;
        } else {
            if (radioOrigenUnidad) radioOrigenUnidad.checked = true;
            cargarUnidadesDisponibles(parseInt(hdnProductoId?.value));
        }
        actualizarCantidadSegunOrigen();
    }

    function esOrigenUnidadFisica() {
        if (productoActualRequiereNumeroSerie) return true;
        if (!panelOrigenStock || panelOrigenStock.classList.contains('hidden')) return false;
        return radioOrigenUnidad?.checked === true;
    }

    function actualizarCantidadSegunOrigen() {
        const esUnidad = esOrigenUnidadFisica();
        if (!txtCantidad) return;
        txtCantidad.readOnly = esUnidad;
        txtCantidad.max = esUnidad ? '1' : '';
        if (esUnidad) txtCantidad.value = 1;
    }

    async function cargarUnidadesDisponibles(productoId) {
        if (!selectProductoUnidad || !productoUnidadError) return;

        show(panelSelectorUnidad);
        selectProductoUnidad.disabled = true;
        selectProductoUnidad.replaceChildren(new Option('Buscando unidades…', ''));
        mostrarUnidadElegida();
        productoUnidadError.textContent = '';
        hide(productoUnidadError);

        try {
            const unidades = await fetchJson(`/api/productos/${productoId}/unidades-disponibles`);
            selectProductoUnidad.replaceChildren(new Option('Elegí una unidad', ''));

            const disponibles = (unidades || []).filter(u => !unidadesSeleccionadasExcepto(u.id ?? u.Id));
            if (disponibles.length === 0) {
                selectProductoUnidad.disabled = true;
                productoUnidadError.textContent = 'Este producto no tiene unidades disponibles.';
                show(productoUnidadError);
                if (linkGestionarUnidades) linkGestionarUnidades.href = `/Producto/Unidades/${productoId}`;
                if (avisoSinUnidades) show(avisoSinUnidades);
                return;
            }

            disponibles.forEach(unidad => {
                const id = unidad.id ?? unidad.Id;
                const label = formatearUnidadDisponible(unidad);
                const option = new Option(label, id);
                option.dataset.label = label;
                selectProductoUnidad.appendChild(option);
            });
            selectProductoUnidad.disabled = false;
        } catch {
            selectProductoUnidad.replaceChildren(new Option('No se pudieron cargar unidades', ''));
            selectProductoUnidad.disabled = true;
            productoUnidadError.textContent = 'No se pudieron traer las unidades. Volvé a buscar el producto.';
            show(productoUnidadError);
        }
    }

    function validarCantidadProductoSeleccionado() {
        const qty = parseInt(txtCantidad?.value) || 0;

        if (esOrigenUnidadFisica() && qty !== 1) {
            if (txtCantidad) txtCantidad.value = 1;
            if (stockError) {
                stockError.textContent = 'Cada unidad se vende de a una: la cantidad tiene que ser 1.';
                show(stockError);
            }
            return false;
        }

        return true;
    }

    // Lo que identifica al pago elegido, para revisarlo sin volver al paso: tarjeta y plan, cheque o nota de crédito.
    function describirPago() {
        const tipo = selectTipoPago?.value;
        const texto = (sel) => $(sel)?.value?.trim() || '';
        const elegida = (select) => (select?.value ? select.selectedOptions?.[0]?.textContent?.trim() : '') || '';
        const plan = getPlanGlobalSeleccionado();
        let partes = [];
        if (esTipoPagoTarjeta(tipo)) partes = [elegida(selectTarjeta), plan ? formatearEtiquetaPlan(plan) : elegida(selectCuotasTarjeta)];
        else if (tipo === TIPO_PAGO.MercadoPago && plan) partes = [formatearEtiquetaPlan(plan)];
        else if (tipo === TIPO_PAGO.Cheque && texto('#txt-num-cheque')) partes = [`N.º ${texto('#txt-num-cheque')}`, texto('#txt-banco-cheque'), texto('#txt-titular-cheque')];
        else if (tipo === TIPO_PAGO.NotaCredito) partes = [elegida(selectNotaCredito)];
        // Efectivo con dólares billete: la cuenta (equivalente y vuelto, o resto en pesos) la escribe moneda-cobro.js.
        else if (window.MonedaCobro?.leer?.($('[data-moneda-cobro]'))?.montoUsd) partes = [$('[data-moneda-cobro-calculo]')?.textContent.trim()];
        return partes.filter(Boolean).join(' · ');
    }

    function actualizarResumenOperacion() {
        const tipoPagoTexto = selectTipoPago?.selectedOptions?.[0]?.textContent?.trim() || 'Sin definir';
        if (selectTipoPago?.value === TIPO_PAGO.NotaCredito) actualizarAvisoNotaCredito();

        if (heroTipoPago) {
            heroTipoPago.textContent = tipoPagoTexto;
        }

        if (heroCliente) {
            heroCliente.textContent = clienteSeleccionado
                ? (clienteSeleccionado.display || `${clienteSeleccionado.nombre} ${clienteSeleccionado.apellido}`.trim())
                : 'Falta elegirlo';
        }

        const detallePago = $('[data-rev-pago-detalle]');
        if (detallePago) detallePago.textContent = describirPago();

        window.VentaWizard?.refreshStepGating?.();
    }

    function debounce(fn, ms) {
        return function (...args) {
            clearTimeout(debounceTimer);
            debounceTimer = setTimeout(() => fn.apply(this, args), ms);
        };
    }

    async function fetchJson(url) {
        const resp = await fetch(url);
        if (!resp.ok) throw new Error(`HTTP ${resp.status}`);
        return resp.json();
    }

    async function postJson(url, body) {
        const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
        const resp = await fetch(url, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': token || ''
            },
            body: JSON.stringify(body)
        });
        if (!resp.ok) throw new Error(`HTTP ${resp.status}`);
        return resp.json();
    }

    // Solo avisa cuando algo falla: que los medios de pago cargaron bien no le sirve a nadie.
    function setEstadoConfiguracionPagosGlobal(message, tone) {
        if (!estadoConfiguracionPagosGlobal) return;
        estadoConfiguracionPagosGlobal.textContent = tone === 'warning' || tone === 'error' ? message : '';
    }

    function normalizarMedioGlobal(medio) {
        return {
            id: Number(getProp(medio, 'id', 'Id')),
            tipoPago: String(getProp(medio, 'tipoPago', 'TipoPago')),
            nombre: getProp(medio, 'nombre', 'Nombre') || 'Medio de pago',
            activo: getProp(medio, 'activo', 'Activo') !== false,
            observaciones: getProp(medio, 'observaciones', 'Observaciones') || '',
            ajuste: getProp(medio, 'ajuste', 'Ajuste') || {},
            tarjetas: (getProp(medio, 'tarjetas', 'Tarjetas') || []).map(t => ({
                id: Number(getProp(t, 'id', 'Id')),
                nombre: getProp(t, 'nombre', 'Nombre') || 'Tarjeta',
                tipoTarjeta: getProp(t, 'tipoTarjeta', 'TipoTarjeta'),
                planesEspecificos: getProp(t, 'planesEspecificos', 'PlanesEspecificos') || []
            })),
            planesGenerales: getProp(medio, 'planesGenerales', 'PlanesGenerales') || []
        };
    }

    function getMediosGlobalesActivos() {
        return configuracionPagosGlobal?.medios || [];
    }

    function getMedioGlobalSeleccionado() {
        const tipoPago = selectTipoPago?.value;
        if (!tipoPago || !configuracionPagosGlobalDisponible) return null;
        return getMediosGlobalesActivos().find(m => m.tipoPago === String(tipoPago)) || null;
    }

    async function cargarConfiguracionPagosGlobal() {
        if (!selectTipoPago) return;

        try {
            const data = await fetchJson('/api/ventas/configuracion-pagos-global');
            const medios = (getProp(data, 'medios', 'Medios') || [])
                .map(normalizarMedioGlobal)
                .filter(m => m.activo);

            configuracionPagosGlobal = { medios };
            // Solo marca disponible cuando hay medios activos; así las rutas
            // gated por configuracionPagosGlobalDisponible no ejecutan con datos vacíos.
            configuracionPagosGlobalDisponible = medios.length > 0;
            aplicarMediosGlobalesAlSelector(medios);

            if (medios.length === 0) {
                setEstadoConfiguracionPagosGlobal('No hay formas de pago activas. Avisale a quien administra el sistema.', 'warning');
            } else {
                setEstadoConfiguracionPagosGlobal('', 'ok');
            }
        } catch {
            configuracionPagosGlobal = null;
            configuracionPagosGlobalDisponible = false;
            setEstadoConfiguracionPagosGlobal('No se pudieron traer los planes de pago. Recargá la página antes de seguir.', 'warning');
        }

        // Se llama únicamente desde el init (cargarConfiguracionPagosGlobal sólo se invoca
        // una vez, al cargar la página): no es un cambio del operador.
        // El selector pudo reemplazarse por los medios configurados: la opción de nota de crédito se repone.
        sincronizarOpcionNotaCredito();
        onTipoPagoChange(true);
    }

    function aplicarMediosGlobalesAlSelector(medios) {
        // Si no hay medios activos, conservar las opciones renderizadas por Razor como fallback.
        // De lo contrario replaceChildren() vaciaría el selector dejándolo sin opciones.
        if (!selectTipoPago || !Array.isArray(medios) || medios.length === 0) return;

        const selectedBefore = selectTipoPago.value;
        // Razor ya renderizó el nombre canónico de cada tipo de pago (enum). El `nombre` de la
        // configuración global es editable y suele venir en minúscula y sin tildes
        // ("credito personal"): si sólo difiere en mayúsculas/tildes se muestra el canónico;
        // cualquier otro nombre configurado se respeta.
        const nombresCanonicos = new Map(
            Array.from(selectTipoPago.options, o => [o.value, o.textContent.trim()]));
        const claveNombre = texto => String(texto ?? '')
            .normalize('NFD').replace(/[̀-ͯ]/g, '').trim().toLowerCase();
        selectTipoPago.replaceChildren();

        medios.forEach(medio => {
            const opt = document.createElement('option');
            opt.value = medio.tipoPago;
            const canonico = nombresCanonicos.get(String(medio.tipoPago));
            opt.textContent = canonico && claveNombre(medio.nombre) === claveNombre(canonico)
                ? canonico
                : medio.nombre;
            opt.dataset.configuracionPagoId = String(medio.id);
            selectTipoPago.appendChild(opt);
        });

        // H4-E2: "Nota de crédito" no es un medio de la configuración global: si la venta ya la traía, se conserva.
        if (selectedBefore === TIPO_PAGO.NotaCredito) {
            const optNc = document.createElement('option');
            optNc.value = TIPO_PAGO.NotaCredito;
            optNc.textContent = 'Nota de crédito';
            selectTipoPago.appendChild(optNc);
        }

        const mantenerSeleccion = medios.some(m => m.tipoPago === selectedBefore) || selectedBefore === TIPO_PAGO.NotaCredito;
        if (mantenerSeleccion) {
            selectTipoPago.value = selectedBefore;
        } else if (selectTipoPago.options.length > 0) {
            selectTipoPago.selectedIndex = 0;
        }
    }

    function normalizarLimiteCuotas(value) {
        const numeric = Number(value);
        if (!Number.isFinite(numeric) || numeric < 1) return null;
        return Math.floor(numeric);
    }

    function getTarjetaInfoSeleccionada() {
        const tarjetaId = parseInt(selectTarjeta?.value);
        if (!tarjetaId) return null;
        return tarjetaInfoCache.find(t => Number(t.id ?? t.Id) === tarjetaId) || null;
    }

    function getCantidadMaximaCuotasTarjeta(info) {
        return normalizarLimiteCuotas(getProp(info, 'cantidadMaximaCuotas', 'CantidadMaximaCuotas')) || 12;
    }

    function normalizarPlanGlobal(plan) {
        return {
            id: Number(getProp(plan, 'id', 'Id')),
            cantidadCuotas: Number(getProp(plan, 'cantidadCuotas', 'CantidadCuotas')) || 1,
            tipoAjuste: getProp(plan, 'tipoAjuste', 'TipoAjuste'),
            ajustePorcentaje: Number(getProp(plan, 'ajustePorcentaje', 'AjustePorcentaje')) || 0,
            etiqueta: getProp(plan, 'etiqueta', 'Etiqueta') || '',
            orden: Number(getProp(plan, 'orden', 'Orden')) || 0,
            observaciones: getProp(plan, 'observaciones', 'Observaciones') || ''
        };
    }

    function getPlanesGlobalesDisponibles() {
        const medio = getMedioGlobalSeleccionado();
        if (!medio) return [];

        const planes = [...(medio.planesGenerales || [])].map(normalizarPlanGlobal);
        const tarjetaId = parseInt(selectTarjeta?.value);
        if (tarjetaId) {
            const tarjeta = medio.tarjetas.find(t => Number(t.id) === tarjetaId);
            if (tarjeta) {
                planes.push(...(tarjeta.planesEspecificos || []).map(normalizarPlanGlobal));
            }
        }

        return planes
            .filter(p => p.cantidadCuotas >= 1)
            .sort((a, b) => a.orden - b.orden || a.cantidadCuotas - b.cantidadCuotas || a.id - b.id);
    }

    function repoblarCuotasDesdePlanesGlobales(planes) {
        if (!selectCuotasTarjeta) return;

        while (selectCuotasTarjeta.options.length) selectCuotasTarjeta.remove(0);

        const cuotas = [...new Set((planes || []).map(p => p.cantidadCuotas).filter(c => c >= 1))]
            .sort((a, b) => a - b);

        if (cuotas.length === 0) {
            const opt = document.createElement('option');
            opt.value = '1';
            opt.textContent = '1 pago';
            selectCuotasTarjeta.appendChild(opt);
            return;
        }

        cuotas.forEach(cantidad => {
            const opt = document.createElement('option');
            opt.value = String(cantidad);
            opt.textContent = cantidad === 1 ? '1 pago' : `${cantidad} cuotas`;
            selectCuotasTarjeta.appendChild(opt);
        });
    }

    function renderPlanesGlobalesSeleccionados() {
        if (!configuracionPagosGlobalDisponible) {
            limpiarSelectorPlanesPago();
            return;
        }

        const planes = getPlanesGlobalesDisponibles();
        repoblarCuotasDesdePlanesGlobales(planes);
        renderSelectorPlanesPago(planes, { mostrarVacio: true });
    }

    function getPlanGlobalSeleccionado() {
        const planId = parseInt(hdnConfiguracionPagoPlanId?.value);
        if (!planId) return null;

        return planesDisponibles.find(p => Number(p.id ?? getProp(p, 'id', 'Id')) === planId) || null;
    }

    function tienePlanGlobalSeleccionado() {
        return Boolean(getPlanGlobalSeleccionado());
    }

    function repoblarCuotasTarjeta(info) {
        if (!selectCuotasTarjeta) return;

        while (selectCuotasTarjeta.options.length) selectCuotasTarjeta.remove(0);

        if (info && getProp(info, 'permiteCuotas', 'PermiteCuotas')) {
            const maxCuotas = getCantidadMaximaCuotasTarjeta(info);
            for (let i = 1; i <= maxCuotas; i++) {
                const opt = document.createElement('option');
                opt.value = i;
                opt.textContent = i === 1 ? '1 pago' : `${i} cuotas`;
                selectCuotasTarjeta.appendChild(opt);
            }
            return;
        }

        const opt = document.createElement('option');
        opt.value = '1';
        opt.textContent = '1 pago';
        selectCuotasTarjeta.appendChild(opt);
    }

    function aplicarLimiteCuotasTarjeta() {
        if (!selectCuotasTarjeta || !esTipoPagoTarjeta(selectTipoPago?.value)) {
            if (panelAvisoCuotasSinInteres) hide(panelAvisoCuotasSinInteres);
            return;
        }

        const info = getTarjetaInfoSeleccionada();
        if (!info) {
            if (panelAvisoCuotasSinInteres) hide(panelAvisoCuotasSinInteres);
            return;
        }

        const selectedBefore = parseInt(selectCuotasTarjeta.value) || 1;
        if (configuracionPagosGlobalDisponible) {
            repoblarCuotasDesdePlanesGlobales(getPlanesGlobalesDisponibles());
        } else {
            repoblarCuotasTarjeta(info);
        }

        const limites = [limiteCuotasExistente]
            .map(normalizarLimiteCuotas)
            .filter(v => v != null);
        const limiteEfectivo = limites.length > 0 ? Math.min(...limites) : null;

        if (limiteEfectivo != null) {
            for (let i = selectCuotasTarjeta.options.length - 1; i >= 0; i--) {
                if (parseInt(selectCuotasTarjeta.options[i].value) > limiteEfectivo) {
                    selectCuotasTarjeta.remove(i);
                }
            }
        }

        const maxDisponible = Array.from(selectCuotasTarjeta.options)
            .map(opt => parseInt(opt.value))
            .filter(Number.isFinite)
            .reduce((max, value) => Math.max(max, value), 1);
        selectCuotasTarjeta.value = String(Math.min(selectedBefore, maxDisponible));

        const mostrarAviso = cuotasLimitadasPorReglaExistente;
        if (panelAvisoCuotasSinInteres) {
            mostrarAviso ? show(panelAvisoCuotasSinInteres) : hide(panelAvisoCuotasSinInteres);
        }
    }

    function getProp(obj, camel, pascal) {
        return obj?.[camel] ?? obj?.[pascal];
    }


    btnImprimirBorrador?.addEventListener('click', function () {
        if (typeof globalThis.print === 'function') {
            globalThis.print();
        }
    });

    btnIrDocumentacion?.addEventListener('click', function () {
        const href = this.dataset.href;
        if (!href) return;

        if (typeof globalThis.open === 'function') {
            globalThis.open(href, '_blank', 'noopener');
            return;
        }

        globalThis.location.href = href;
    });

    // ── 1. Client Search ──────────────────────────────────────────────
    function abrirLista(input, lista) {
        show(lista);
        input?.setAttribute('aria-expanded', 'true');
        input?.removeAttribute('aria-activedescendant');
    }

    function cerrarLista(input, lista) {
        hide(lista);
        input?.setAttribute('aria-expanded', 'false');
        input?.removeAttribute('aria-activedescendant');
    }

    // Sin este aviso, una búsqueda que falló parece «no existe».
    function avisarBusquedaFallida(input, lista) {
        lista.innerHTML = '<p class="venta-buscador__vacio">No se pudo buscar. Escribí de nuevo para reintentar.</p>';
        abrirLista(input, lista);
    }

    inputBuscarCliente?.addEventListener('input', debounce(async function () {
        const term = this.value.trim();
        if (term.length < 2) { cerrarLista(inputBuscarCliente, dropdownClientes); return; }

        try {
            const data = await fetchJson(`/api/ventas/BuscarClientes?term=${encodeURIComponent(term)}&take=10`);
            if (!data.length) {
                dropdownClientes.innerHTML = '<p class="venta-buscador__vacio">No encontramos ese cliente.</p>';
                abrirLista(inputBuscarCliente, dropdownClientes);
                return;
            }

            // XSS-A-001: todos los datos del cliente son texto libre persistido => se escapan en contenido y atributos.
            dropdownClientes.innerHTML = data.map((c, i) => `
                <div class="venta-buscador__opcion" role="option" id="cliente-opcion-${i}" aria-selected="false"
                     data-id="${esc(c.id)}" data-nombre="${esc(c.nombre)}" data-apellido="${esc(c.apellido)}" data-tipo-doc="${esc(c.tipoDocumento)}" data-num-doc="${esc(c.numeroDocumento)}"
                     data-telefono="${esc(c.telefono)}" data-domicilio="${esc(c.domicilio)}" data-localidad="${esc(c.localidad)}"
                     data-provincia="${esc(c.provincia)}" data-cp="${esc(c.codigoPostal)}"
                     data-requiere-actualizacion="${c.requiereActualizacion ? '1' : ''}" data-dias-sin-actualizar="${esc(c.diasSinActualizar || 0)}">
                    <span class="venta-buscador__nombre">${esc(c.display)}</span>
                    <span class="venta-buscador__dato">${esc(c.tipoDocumento)}: ${esc(c.numeroDocumento)} ${c.telefono ? '· ' + esc(c.telefono) : ''}</span>
                </div>
            `).join('');
            abrirLista(inputBuscarCliente, dropdownClientes);
        } catch { avisarBusquedaFallida(inputBuscarCliente, dropdownClientes); }
    }, 300));

    // Teclado de los buscadores (cliente / producto): las flechas mueven la opción resaltada y Enter elige la resaltada (o la
    // primera). Con una lista abierta, Enter nunca llega al formulario.
    function bindTecladoBuscador(input, dropdown) {
        if (!input || !dropdown) return;
        const opciones = () => Array.from(dropdown.querySelectorAll('[data-id]'));
        const abierto = () => !dropdown.classList.contains('hidden') && opciones().length > 0;
        const resaltar = (lista, i) => {
            lista.forEach((el, n) => {
                el.setAttribute('aria-selected', n === i ? 'true' : 'false');
                if (n !== i) return;
                input.setAttribute('aria-activedescendant', el.id);
                el.scrollIntoView({ block: 'nearest' });
            });
        };
        input.addEventListener('keydown', event => {
            if (event.isComposing) return;
            if (event.key === 'Enter' && !dropdown.classList.contains('hidden') && opciones().length === 0) {
                event.preventDefault();
                event.stopPropagation();
                return;
            }
            if (!abierto()) return;
            const lista = opciones();
            const actual = lista.findIndex(el => el.getAttribute('aria-selected') === 'true');
            if (event.key === 'ArrowDown') {
                event.preventDefault();
                resaltar(lista, Math.min(actual + 1, lista.length - 1));
            } else if (event.key === 'ArrowUp') {
                event.preventDefault();
                resaltar(lista, Math.max(actual - 1, 0));
            } else if (event.key === 'Enter') {
                event.preventDefault();
                event.stopPropagation();
                (lista[actual >= 0 ? actual : 0]).click();
            } else if (event.key === 'Escape') {
                cerrarLista(input, dropdown);
            }
        });
    }
    bindTecladoBuscador(inputBuscarCliente, dropdownClientes);
    bindTecladoBuscador(inputBuscarProducto, dropdownProductos);

    dropdownClientes?.addEventListener('click', function (e) {
        const item = e.target.closest('[data-id]');
        if (!item) return;

        clienteSeleccionado = {
            id: item.dataset.id,
            nombre: item.dataset.nombre,
            apellido: item.dataset.apellido,
            tipoDocumento: item.dataset.tipoDoc,
            numeroDocumento: item.dataset.numDoc,
            telefono: item.dataset.telefono || '',
            domicilio: item.dataset.domicilio || '',
            localidad: item.dataset.localidad || '',
            provincia: item.dataset.provincia || '',
            codigoPostal: item.dataset.cp || ''
        };

        hdnClienteId.value = clienteSeleccionado.id;
        cargarNotasCreditoCliente();
        infoClienteNombre.textContent = `${clienteSeleccionado.nombre} ${clienteSeleccionado.apellido}`;
        infoClienteDoc.textContent = `${clienteSeleccionado.tipoDocumento}: ${clienteSeleccionado.numeroDocumento}`;

        show(infoCliente);
        cerrarLista(inputBuscarCliente, dropdownClientes);
        inputBuscarCliente.value = '';
        hide(inputBuscarCliente.parentElement);
        // El buscador desaparece: el foco pasa al botón que quedó en su lugar.
        btnLimpiarCliente?.focus();
        actualizarResumenOperacion();

        invalidarVerificacionCrediticia();
        onTipoPagoChange();
        // ENVIO-ML4: si el paso Envío ya está tildado (p.ej. venta convertida desde una
        // cotización con envío), re-precargar con el cliente recién elegido.
        document.dispatchEvent(new CustomEvent('venta:cliente-seleccionado', { detail: clienteSeleccionado }));

        // Aviso periódico de actualización de datos (lo decide el servidor según la configuración global).
        avisoRevisionMostrado = false;
        if (item.dataset.requiereActualizacion === '1') {
            mostrarAvisoActualizacion(
                `${clienteSeleccionado.nombre} ${clienteSeleccionado.apellido}`.trim(),
                Number(item.dataset.diasSinActualizar) || 0);
        }
    });

    // Aviso de datos vencidos en Venta: se muestra al elegir el cliente, al abrir una venta que ya
    // trae cliente (editar / convertir cotización) y una vez más al llegar a «Revisar y confirmar».
    let avisoRevisionMostrado = false;

    function mostrarAvisoActualizacion(nombre, dias) {
        if (!clienteSeleccionado) return;
        window.ClienteActualizarDatos?.mostrar({
            id: clienteSeleccionado.id,
            nombre: nombre,
            dias: dias,
            nuevaPestana: true,
            ignorarPospuesto: true
        });
    }

    async function verificarActualizacionCliente() {
        if (!clienteSeleccionado || !clienteSeleccionado.id) return;
        const id = clienteSeleccionado.id;
        try {
            const resp = await fetch('/api/ventas/EstadoActualizacionDatosCliente?clienteId=' + encodeURIComponent(id),
                { headers: { Accept: 'application/json' } });
            if (!resp.ok) return;
            const estado = await resp.json();
            if (estado.requiereActualizacion && clienteSeleccionado && clienteSeleccionado.id === id) {
                mostrarAvisoActualizacion(
                    `${clienteSeleccionado.nombre || ''} ${clienteSeleccionado.apellido || ''}`.trim(),
                    estado.diasSinActualizar || 0);
            }
        } catch { /* aviso accesorio */ }
    }

    document.addEventListener('venta:wizard-paso-activo', function (e) {
        if (e.detail?.step !== 'revisar') return;
        actualizarResumenOperacion();
        renderRevisionProductos();
        // Si la venta abre directo en este paso, el aviso ya se pidió al cargar.
        if (avisoRevisionMostrado || e.detail?.inicial) return;
        avisoRevisionMostrado = true;
        verificarActualizacionCliente();
    });

    btnLimpiarCliente?.addEventListener('click', function () {
        clienteSeleccionado = null;
        hdnClienteId.value = '';
        cargarNotasCreditoCliente();
        infoClienteNombre.textContent = '';
        infoClienteDoc.textContent = '';
        hide(infoCliente);
        show(inputBuscarCliente.parentElement);
        inputBuscarCliente.value = '';
        invalidarVerificacionCrediticia();
        inputBuscarCliente.focus();
        actualizarResumenOperacion();
    });

    // Close dropdowns on outside click
    document.addEventListener('click', function (e) {
        if (!e.target.closest('#input-buscar-cliente') && !e.target.closest('#dropdown-clientes')) {
            cerrarLista(inputBuscarCliente, dropdownClientes);
        }
        if (!e.target.closest('#input-buscar-producto') && !e.target.closest('#dropdown-productos')) {
            cerrarLista(inputBuscarProducto, dropdownProductos);
        }
    });

    // ── 2. Product Search ─────────────────────────────────────────────
    // Semáforo de stock del buscador. Mismo criterio que Dashboard y AlertaStock:
    // sin stock en rojo, en o por debajo del mínimo del producto en ámbar. Para
    // productos con trazabilidad individual lo vendible son las unidades físicas
    // registradas, no el stock agregado.
    const UMBRAL_STOCK_BAJO_SIN_MINIMO = 3;

    function calcularEstadoStock(p) {
        const disponible = p.requiereNumeroSerie
            ? Number(p.unidadesEnStock ?? 0)
            : Number(p.stockActual ?? 0);

        if (!(disponible > 0)) return { estado: 'sin-stock', etiqueta: 'Sin stock' };

        const minimo = Number(p.stockMinimo ?? 0);
        const umbral = minimo > 0 ? minimo : UMBRAL_STOCK_BAJO_SIN_MINIMO;
        if (disponible <= umbral) return { estado: 'stock-bajo', etiqueta: 'Stock bajo' };

        return { estado: 'ok', etiqueta: '' };
    }

    function renderStockInfo(p) {
        if (p.unidadesEnStock <= 0) return `Stock: ${p.stockActual}`;
        const conciliar = p.stockSinIdentificar < 0 ? ' · <strong>Revisar conciliación</strong>' : '';
        if (p.requiereNumeroSerie || p.stockSinIdentificar < 0) {
            return `Stock total: ${p.stockActual} · Identificadas: ${p.unidadesEnStock}${conciliar}`;
        }
        return `Stock total: ${p.stockActual} · Identificadas: ${p.unidadesEnStock} · Sin identificar: ${p.stockSinIdentificar}`;
    }

    inputBuscarProducto?.addEventListener('input', debounce(async function () {
        const term = this.value.trim();
        if (term.length < 2) { cerrarLista(inputBuscarProducto, dropdownProductos); return; }

        const params = new URLSearchParams({ term, take: 20 });
        const catId = filtroCategoria?.value;
        const marId = filtroMarca?.value;
        const pMin = filtroPrecioMin?.value;
        const pMax = filtroPrecioMax?.value;
        const soloStock = filtroSoloStock?.checked;

        if (catId) params.set('categoriaId', catId);
        if (marId) params.set('marcaId', marId);
        if (pMin) params.set('precioMin', pMin);
        if (pMax) params.set('precioMax', pMax);
        if (soloStock !== undefined) params.set('soloConStock', soloStock);

        try {
            const data = await fetchJson(`/api/ventas/BuscarProductos?${params}`);
            if (!data.length) {
                dropdownProductos.innerHTML = `<p class="venta-buscador__vacio">No encontramos ese producto${soloStock ? ' con stock' : ''}.</p>`;
                abrirLista(inputBuscarProducto, dropdownProductos);
                return;
            }

            dropdownProductos.innerHTML = data.map((p, i) => {
                const marcaTexto = [p.marca, p.submarca].filter(Boolean).join(' ');
                const estadoStock = calcularEstadoStock(p);
                return `
                <div class="venta-buscador__opcion venta-producto-opcion" role="option" id="producto-opcion-${i}" aria-selected="false"
                     data-estado-stock="${estadoStock.estado}"
                     data-id="${p.id}" data-codigo="${esc(p.codigo)}" data-nombre="${esc(p.nombre)}" data-precio="${p.precioVenta}" data-stock="${p.stockActual}" data-requiere-numero-serie="${p.requiereNumeroSerie ? 'true' : 'false'}" data-unidades-en-stock="${p.unidadesEnStock ?? 0}" data-stock-sin-identificar="${p.stockSinIdentificar ?? 0}">
                    <span class="venta-buscador__renglon">
                        <span class="venta-buscador__nombre">${esc(p.nombre)}</span>
                        <span class="venta-buscador__precio">${formatCurrency(p.precioVenta)}</span>
                    </span>
                    <span class="venta-buscador__dato">${[p.codigo, marcaTexto, p.categoria, p.caracteristicasResumen].filter(Boolean).map(esc).join(' · ')}</span>
                    <span class="venta-buscador__dato"><span class="venta-producto-opcion__stock">${renderStockInfo(p)}</span>${estadoStock.etiqueta ? ` <span class="venta-producto-opcion__badge">${estadoStock.etiqueta}</span>` : ''}</span>
                </div>
            `;
            }).join('');
            abrirLista(inputBuscarProducto, dropdownProductos);
        } catch { avisarBusquedaFallida(inputBuscarProducto, dropdownProductos); }
    }, 300));

    dropdownProductos?.addEventListener('click', async function (e) {
        const item = e.target.closest('[data-id]');
        if (!item) return;

        const requiereNumeroSerie = parseBool(item.dataset.requiereNumeroSerie);
        hdnProductoId.value = item.dataset.id;
        hdnProductoCodigo.value = item.dataset.codigo;
        hdnProductoPrecio.value = item.dataset.precio;
        hdnProductoStock.value = item.dataset.stock;
        if (hdnProductoRequiereNumeroSerie) {
            hdnProductoRequiereNumeroSerie.value = requiereNumeroSerie ? 'true' : 'false';
        }
        productoActualUnidadesEnStock = Number(item.dataset.unidadesEnStock || 0);
        productoActualStockSinIdentificar = Number(item.dataset.stockSinIdentificar || 0);
        productoActualRequiereNumeroSerie = requiereNumeroSerie;
        txtProductoSeleccionado.value = `${item.dataset.codigo} - ${item.dataset.nombre}`;
        txtCantidad.value = 1;
        if (txtDescuentoItem) txtDescuentoItem.value = 0;
        hide(stockError);

        show(panelAgregarProducto);
        cerrarLista(inputBuscarProducto, dropdownProductos);
        inputBuscarProducto.value = '';

        configurarOrigenStockProducto(requiereNumeroSerie, productoActualUnidadesEnStock, productoActualStockSinIdentificar);
        // Después de configurar el origen: con stock no trazado en 0 se elige la unidad física y la advertencia no aplica.
        actualizarAdvertenciaStockSinIdentificar();
        txtCantidad.focus();
        txtCantidad.select?.();
    });

    // Stock validation on quantity change
    txtCantidad?.addEventListener('input', function () {
        if (!validarCantidadProductoSeleccionado()) return;

        const qty = parseInt(this.value) || 0;
        const stock = parseInt(hdnProductoStock.value) || 0;
        if (qty > stock) {
            this.setAttribute('aria-invalid', 'true');
            stockError.textContent = `No alcanza el stock: hay ${stock}.`;
            show(stockError);
        } else {
            this.removeAttribute('aria-invalid');
            hide(stockError);
        }
        actualizarAdvertenciaStockSinIdentificar();
    });

    function actualizarAdvertenciaStockSinIdentificar() {
        if (!advertenciaStockSinIdentificar) return;
        // No mostrar advertencia cuando se usa unidad física o producto estricto
        if (esOrigenUnidadFisica()) {
            hide(advertenciaStockSinIdentificar);
            return;
        }
        const cantidad = parseInt(txtCantidad?.value) || 0;
        if (productoActualStockSinIdentificar < 0) {
            advertenciaStockSinIdentificar.textContent = 'Revisar conciliación: hay más unidades identificadas que stock.';
            show(advertenciaStockSinIdentificar);
        } else if (cantidad > productoActualStockSinIdentificar && productoActualUnidadesEnStock > 0) {
            advertenciaStockSinIdentificar.textContent = 'La cantidad supera el stock común. Elegí «Una unidad identificada».';
            show(advertenciaStockSinIdentificar);
        } else {
            hide(advertenciaStockSinIdentificar);
        }
    }

    // ── 3. Add Product ────────────────────────────────────────────────
    selectProductoUnidad?.addEventListener('change', function () {
        if (this.value) hide(productoUnidadError);
        mostrarUnidadElegida();
    });

    // Cambio de origen de stock (radio buttons)
    radioOrigenNoTrazado?.addEventListener('change', function () {
        if (!this.checked) return;
        limpiarSelectorUnidad();
        if (origenStockError) { origenStockError.textContent = ''; hide(origenStockError); }
        actualizarCantidadSegunOrigen();
        actualizarAdvertenciaStockSinIdentificar();
    });

    radioOrigenUnidad?.addEventListener('change', function () {
        if (!this.checked) return;
        if (origenStockError) { origenStockError.textContent = ''; hide(origenStockError); }
        actualizarCantidadSegunOrigen();
        actualizarAdvertenciaStockSinIdentificar();
        cargarUnidadesDisponibles(parseInt(hdnProductoId?.value));
    });

    btnAgregarProducto?.addEventListener('click', function () {
        const productoId = parseInt(hdnProductoId.value);
        const codigo = hdnProductoCodigo.value;
        const nombre = txtProductoSeleccionado.value.replace(`${codigo} - `, '');
        const precioUnitario = parseFloat(hdnProductoPrecio.value) || 0;
        const stock = parseInt(hdnProductoStock.value) || 0;
        const cantidad = Number(txtCantidad.value);
        const descuentoPct = puedeDescuentos ? (parseFloat(txtDescuentoItem?.value) || 0) : 0;
        const requiereNumeroSerie = parseBool(hdnProductoRequiereNumeroSerie?.value);
        const origenEsUnidad = esOrigenUnidadFisica();

        // Determinar unidad según origen
        const productoUnidadId = origenEsUnidad ? (parseInt(selectProductoUnidad?.value) || null) : null;
        const productoUnidadLabel = origenEsUnidad
            ? selectProductoUnidad?.selectedOptions?.[0]?.dataset?.label || selectProductoUnidad?.selectedOptions?.[0]?.textContent?.trim() || ''
            : '';

        if (!productoId) return;
        if (!Number.isInteger(cantidad) || cantidad < 1) {
            if (stockError) {
                stockError.textContent = 'Ingresá una cantidad entera mayor que cero.';
                show(stockError);
            }
            txtCantidad.focus();
            return;
        }

        // Validar origen seleccionado para productos flexibles con unidades físicas
        if (!requiereNumeroSerie && productoActualUnidadesEnStock > 0 && panelOrigenStock && !panelOrigenStock.classList.contains('hidden')) {
            const origenSeleccionado = radioOrigenNoTrazado?.checked || radioOrigenUnidad?.checked;
            if (!origenSeleccionado) {
                if (origenStockError) {
                    origenStockError.textContent = 'Elegí de dónde sale el producto.';
                    show(origenStockError);
                }
                return;
            }
        }

        // Validar cantidad con unidad física
        if (origenEsUnidad && cantidad !== 1) {
            if (stockError) {
                stockError.textContent = 'Cada unidad se vende de a una: la cantidad tiene que ser 1.';
                show(stockError);
            }
            txtCantidad.value = 1;
            return;
        }

        // Validar unidad física requerida
        if (origenEsUnidad && !productoUnidadId) {
            if (selectProductoUnidad?.disabled) {
                if (productoUnidadError) productoUnidadError.textContent = 'Este producto no tiene unidades disponibles.';
                const pId = parseInt(hdnProductoId?.value) || 0;
                if (pId && linkGestionarUnidades) linkGestionarUnidades.href = `/Producto/Unidades/${pId}`;
                if (avisoSinUnidades) show(avisoSinUnidades);
            } else {
                if (productoUnidadError) productoUnidadError.textContent = requiereNumeroSerie
                    ? 'Elegí qué unidad se lleva.'
                    : 'Elegí una unidad o cambiá a «Stock común».';
                selectProductoUnidad?.focus();
            }
            if (productoUnidadError) show(productoUnidadError);
            return;
        }

        // Validar unidad no duplicada
        if (origenEsUnidad && productoUnidadId && unidadesSeleccionadasExcepto(productoUnidadId)) {
            if (productoUnidadError) {
                productoUnidadError.textContent = 'Esa unidad ya está en la venta.';
                show(productoUnidadError);
            }
            return;
        }

        // Bloquear venta desde stock no trazado cuando el saldo es negativo (inconsistencia de conciliación)
        if (!origenEsUnidad && productoActualStockSinIdentificar < 0) {
            if (stockError) {
                stockError.textContent = 'No se puede vender del stock común: hay más unidades identificadas que stock. Elegí una unidad o revisá la conciliación.';
                show(stockError);
            }
            return;
        }

        // Validar stock no trazado
        if (!origenEsUnidad && productoActualStockSinIdentificar >= 0 && cantidad > productoActualStockSinIdentificar) {
            if (stockError) {
                stockError.textContent = `No alcanza el stock común: hay ${productoActualStockSinIdentificar}. Elegí «Una unidad identificada» o bajá la cantidad.`;
                show(stockError);
            }
            return;
        }

        // Validar stock total (solo para stock no trazado; unidad física ya fue validada por disponibilidad en cargarUnidadesDisponibles)
        if (!origenEsUnidad && cantidad > stock) {
            if (stockError) { stockError.textContent = `No alcanza el stock: hay ${stock}.`; show(stockError); }
            return;
        }

        // Agregar al carrito
        const existing = origenEsUnidad
            ? null
            : detalles.find(d => d.productoId === productoId && !d.productoUnidadId && (puedeDescuentos || !d.lineaId));
        if (existing) {
            const newQty = existing.cantidad + cantidad;
            if (newQty > stock) {
                if (stockError) { stockError.textContent = `No alcanza el stock: hay ${stock} y ya pusiste ${existing.cantidad}.`; show(stockError); }
                return;
            }
            existing.cantidad = newQty;
            // Sin permiso la línea conserva su descuento (el navegador lo ve en 0; el servidor lo
            // mantiene) y el subtotal real vuelve del preview.
            if (puedeDescuentos) existing.descuento = descuentoPct;
            existing.subtotal = calcularSubtotalLinea(existing.precioUnitario, newQty, existing.descuento);
            filaAResaltar = detalles.indexOf(existing);
        } else {
            const subtotal = calcularSubtotalLinea(precioUnitario, cantidad, descuentoPct);
            detalles.push({
                productoId,
                codigo,
                nombre,
                cantidad,
                precioUnitario,
                descuento: descuentoPct,
                subtotal,
                stock,
                stockConocido: hdnProductoStock?.value !== '',
                cantidadInicial: 0,
                requiereNumeroSerie,
                productoUnidadId,
                productoUnidadLabel,
                tipoArmado: null,
                entregaCajaCerrada: false,
                enviarADomicilio: true,
                tieneUnidades: productoActualUnidadesEnStock > 0
            });
            filaAResaltar = detalles.length - 1;
        }

        cerrarPanelProducto();
        renderDetalles();
        invalidarVerificacionCrediticia();
        recalcularTotales();
        // Listo para el producto siguiente. En pantallas táctiles no: abriría el teclado encima de lo que se acaba de agregar.
        if (window.matchMedia('(pointer: fine)').matches) inputBuscarProducto?.focus();
    });

    function cerrarPanelProducto() {
        hide(panelAgregarProducto);
        hdnProductoId.value = '';
        if (hdnProductoRequiereNumeroSerie) hdnProductoRequiereNumeroSerie.value = '';
        txtProductoSeleccionado.value = '';
        txtCantidad.readOnly = false;
        txtCantidad.max = '';
        txtCantidad.removeAttribute('aria-invalid');
        hide(stockError);
        productoActualUnidadesEnStock = 0;
        productoActualStockSinIdentificar = 0;
        productoActualRequiereNumeroSerie = false;
        hide(advertenciaStockSinIdentificar);
        limpiarOrigenStock();
        limpiarSelectorUnidad();
    }

    btnDescartarProducto?.addEventListener('click', () => {
        cerrarPanelProducto();
        clearFeedback();
        inputBuscarProducto?.focus();
    });

    function calcularSubtotalLinea(precio, cantidad, descPct) {
        const bruto = precio * cantidad;
        return bruto - (bruto * descPct / 100);
    }

    function obtenerMaximoCantidadEditable(detalle) {
        if (!detalle.stockConocido) return null;

        // Al editar, la cantidad ya incluida en la venta se puede conservar o
        // disminuir. Sólo el incremento consume el stock disponible actual.
        return (detalle.cantidadInicial || 0) + detalle.stock;
    }

    // ── 4. Render Details Table ───────────────────────────────────────
    // Unidad física por línea (Fase 8.2.S). Permite vincular, cambiar o quitar la
    // unidad sin eliminar la línea: ese ciclo "borrar y volver a agregar" era la
    // única salida cuando el guardado fallaba con "No hay stock no trazado
    // suficiente" en una línea ya cargada (p. ej. al editar una cotización).
    function renderUnidadLinea(d, i) {
        if (d.productoUnidadId) {
            const quitar = d.requiereNumeroSerie
                ? ''
                : `<button type="button" class="erp-enlace" data-quitar-unidad="${i}">Quitar unidad</button>`;
            return `
            <div class="venta-linea" data-linea-unidad="${i}">
                <span>Unidad: ${esc(d.productoUnidadLabel || d.productoUnidadId)}</span>
                <button type="button" class="erp-enlace" data-asignar-unidad="${i}">Cambiar unidad</button>
                ${quitar}
            </div>`;
        }
        // Solo para productos con unidades identificadas: en los demás no hay nada que elegir.
        if (!d.requiereNumeroSerie && !d.tieneUnidades) return '';
        return `
        <div class="venta-linea" data-linea-unidad="${i}"${d.requiereNumeroSerie ? ' data-falta-unidad' : ''}>
            ${d.requiereNumeroSerie ? '<span class="erp-campo__error">Falta elegir la unidad</span>' : ''}
            <button type="button" class="erp-enlace" data-asignar-unidad="${i}">Elegir unidad</button>
        </div>`;
    }

    // Las líneas ya guardadas no traen cuántas unidades identificadas tiene el producto: se pregunta una vez por producto.
    async function consultarUnidadesDeLineas() {
        const pendientes = [...new Set(detalles
            .filter(d => !d.requiereNumeroSerie && !d.productoUnidadId && d.tieneUnidades === undefined)
            .map(d => d.productoId))];
        await Promise.all(pendientes.map(async (productoId) => {
            let hay = false;
            try { hay = ((await fetchJson(`/api/productos/${productoId}/unidades-disponibles`)) || []).length > 0; } catch { /* dato accesorio */ }
            detalles.filter(d => d.productoId === productoId).forEach(d => { d.tieneUnidades = hay; });
        }));
        if (detalles.some(d => d.tieneUnidades)) renderDetalles();
    }

    // Armado opcional por línea: "Sin armado" (vacío), "Caja cerrada" (explícito, sin costo) o un
    // Armado N.º 1..6. Se cobra por unidad (precio × cantidad); el servidor recalcula con el precio global.
    function valorArmadoSeleccionado(d) {
        if (d.entregaCajaCerrada) return ARMADO_CAJA_CERRADA;
        return d.tipoArmado ? String(d.tipoArmado) : '';
    }

    function renderArmadoLinea(d, i) {
        if (armadosDisponibles.length === 0) return '';

        const valor = valorArmadoSeleccionado(d);
        // Texto corto («N.º 5 dom. · $3.000»): el rótulo «Armado» ya está al lado. La cuenta va debajo (data-armado-costo).
        const precioCorto = (p) => formatCurrency(p).replace(/,00$/, '').replace(/^\$\s*/, '$');
        const opciones = armadosDisponibles.map(a =>
            `<option value="${a.tipo}"${valor === String(a.tipo) ? ' selected' : ''}>${esc(a.nombre.replace('Armado ', '').replace(' — Domiciliario', ' dom.'))}${a.precio > 0 ? ' · ' + precioCorto(a.precio) : ''}</option>`
        ).join('');
        const elegido = armadosDisponibles.find(a => String(a.tipo) === valor);
        const costo = elegido
            ? `<span class="venta-linea__dato" data-armado-costo="${i}">${elegido.precio > 0 ? `${d.cantidad} × ${formatCurrency(elegido.precio)} = ${formatCurrency(elegido.precio * d.cantidad)}` : 'Sin costo'}</span>`
            : '';

        return `
        <div class="venta-linea" data-linea-armado="${i}">
            <label for="detalle-armado-${i}">Armado</label>
            <select id="detalle-armado-${i}" class="select-erp venta-linea__lista" data-armado-select="${i}">
                <option value=""${valor === '' ? ' selected' : ''}>Sin armado</option>
                <option value="${ARMADO_CAJA_CERRADA}"${valor === ARMADO_CAJA_CERRADA ? ' selected' : ''}>En caja cerrada</option>
                ${opciones}
            </select>
            ${costo}
        </div>`;
    }

    function aplicarArmadoLinea(index, valor) {
        const detalle = detalles[index];
        if (!detalle) return;

        detalle.entregaCajaCerrada = valor === ARMADO_CAJA_CERRADA;
        detalle.tipoArmado = valor && valor !== ARMADO_CAJA_CERRADA ? parseInt(valor, 10) : null;

        renderDetalles();
        tbodyDetalles?.querySelector(`[data-armado-select="${index}"]`)?.focus();
        invalidarVerificacionCrediticia();
        recalcularTotales();
    }

    function mostrarErrorUnidadLinea(index, mensaje) {
        const error = tbodyDetalles?.querySelector(`[data-error-unidad="${index}"]`);
        if (!error) { showFeedback(mensaje, 'error'); return; }
        error.textContent = mensaje;
        error.classList.remove('hidden');
    }

    async function abrirEditorUnidadLinea(index) {
        const detalle = detalles[index];
        const contenedor = tbodyDetalles?.querySelector(`[data-linea-unidad="${index}"]`);
        if (!detalle || !contenedor) return;

        contenedor.innerHTML = `
            <label for="detalle-unidad-${index}">Unidad</label>
            <select id="detalle-unidad-${index}" class="select-erp venta-linea__lista" data-select-unidad="${index}" aria-describedby="detalle-unidad-error-${index}" disabled>
                <option value="">Buscando unidades…</option>
            </select>
            <button type="button" class="btn-erp-secondary btn-erp-sm" data-confirmar-unidad="${index}">Usar esta</button>
            <button type="button" class="btn-erp-ghost btn-erp-sm" data-cancelar-unidad="${index}">Dejar como estaba</button>
            <p id="detalle-unidad-error-${index}" class="erp-campo__error hidden" data-error-unidad="${index}" role="alert"></p>`;

        const select = contenedor.querySelector(`[data-select-unidad="${index}"]`);
        if (!select) return;

        try {
            const unidades = await fetchJson(`/api/productos/${detalle.productoId}/unidades-disponibles`);
            select.replaceChildren(new Option('Elegí una unidad', ''));

            (unidades || [])
                .filter(u => !unidadesSeleccionadasExcepto(u.id ?? u.Id, index))
                .forEach(unidad => {
                    const label = formatearUnidadDisponible(unidad);
                    const option = new Option(label, unidad.id ?? unidad.Id);
                    option.dataset.label = label;
                    select.appendChild(option);
                });

            // La unidad ya vinculada puede no figurar entre las disponibles: se agrega
            // para no perderla al abrir el selector sólo para revisarla.
            const unidadActual = detalle.productoUnidadId;
            if (unidadActual && !Array.from(select.options).some(o => o.value === String(unidadActual))) {
                const option = new Option(detalle.productoUnidadLabel || `Unidad ${unidadActual}`, unidadActual);
                option.dataset.label = detalle.productoUnidadLabel || '';
                select.appendChild(option);
            }

            if (select.options.length <= 1) {
                select.disabled = true;
                mostrarErrorUnidadLinea(index, 'Este producto no tiene unidades disponibles. Se cargan en Producto, Unidades.');
                return;
            }

            select.disabled = false;
            if (unidadActual) select.value = String(unidadActual);
            select.focus();
        } catch {
            select.replaceChildren(new Option('No se pudieron cargar unidades', ''));
            select.disabled = true;
            mostrarErrorUnidadLinea(index, 'No se pudieron traer las unidades. Probá de nuevo.');
        }
    }

    function aplicarUnidadLinea(index) {
        const detalle = detalles[index];
        const select = tbodyDetalles?.querySelector(`[data-select-unidad="${index}"]`);
        if (!detalle || !select) return;

        const unidadId = parseInt(select.value) || null;
        if (!unidadId) {
            mostrarErrorUnidadLinea(index, 'Elegí una unidad de la lista.');
            return;
        }
        if (unidadesSeleccionadasExcepto(unidadId, index)) {
            mostrarErrorUnidadLinea(index, 'Esa unidad ya está en otra línea.');
            return;
        }
        // Misma regla que el alta y que el backend: una unidad física = un artículo.
        if (detalle.cantidad !== 1) {
            mostrarErrorUnidadLinea(index, 'Cada unidad se vende de a una. Bajá la cantidad a 1 o agregá el producto otra vez.');
            return;
        }

        const opcion = select.selectedOptions[0];
        detalle.productoUnidadId = unidadId;
        detalle.productoUnidadLabel = opcion?.dataset?.label || opcion?.textContent?.trim() || '';
        renderDetalles();
    }

    function quitarUnidadLinea(index) {
        const detalle = detalles[index];
        if (!detalle || detalle.requiereNumeroSerie) return;
        detalle.productoUnidadId = null;
        detalle.productoUnidadLabel = '';
        renderDetalles();
    }

    // Línea recién agregada: se marca un momento para que se vea dónde quedó el producto.
    let filaAResaltar = -1;

    function resaltarFilaNueva() {
        const fila = filaAResaltar >= 0 ? tbodyDetalles.children[filaAResaltar] : null;
        filaAResaltar = -1;
        if (!fila) return;
        fila.classList.add('venta-detalle__nueva');
        window.setTimeout(() => fila.classList.remove('venta-detalle__nueva'), 1500);
    }

    // «2 × Producto … importe» en Revisar y confirmar.
    function renderRevisionProductos() {
        const lista = document.getElementById('revision-productos');
        if (!lista) return;
        lista.innerHTML = detalles.map(d => {
            const armado = armadosDisponibles.find(a => String(a.tipo) === valorArmadoSeleccionado(d));
            const datos = [
                d.productoUnidadId ? `Unidad ${d.productoUnidadLabel || d.productoUnidadId}` : '',
                puedeDescuentos && d.descuento > 0 ? `${formatPercent(d.descuento)}% de descuento` : '',
                d.entregaCajaCerrada ? 'En caja cerrada' : (armado ? armado.nombre : '')
            ].filter(Boolean).map(esc).join(' · ');
            return `<div><dt>${d.cantidad} × ${esc(d.nombre)}${datos ? `<span class="erp-campo__ayuda">${datos}</span>` : ''}</dt><dd>${formatCurrency(d.subtotal)}</dd></div>`;
        }).join('');
        const descuento = descuentoGeneralPedido();
        if (detalles.length > 0 && descuento > 0) {
            lista.insertAdjacentHTML('beforeend', `<div><dt>Descuento sobre el total</dt><dd>-${formatCurrency(descuento)}</dd></div>`);
        }
    }

    function renderDetalles() {
        if (detalles.length === 0) {
            tbodyDetalles.innerHTML = '';
            show(detallesVacio);
            hide(tbodyDetalles.closest('table'));
            detallesHiddenInputs.innerHTML = '';
            renderEnvioProductos();
            renderRevisionProductos();
            actualizarResumenOperacion();
            return;
        }

        hide(detallesVacio);
        show(tbodyDetalles.closest('table'));

        tbodyDetalles.innerHTML = detalles.map((d, i) => {
            const maximoCantidad = obtenerMaximoCantidadEditable(d);
            const atributoMaximo = maximoCantidad !== null && maximoCantidad >= 1
                ? `max="${maximoCantidad}"`
                : '';
            // Los roles se escriben porque en el teléfono la fila se dibuja como tarjeta y el navegador deja de tratarla como tabla.
            return `
            <tr role="row">
                <td role="cell" class="venta-detalle__producto">
                    <p class="venta-detalle__nombre">${esc(d.nombre)}</p>
                    <p class="venta-detalle__codigo">${esc(d.codigo)}</p>
                    ${renderUnidadLinea(d, i)}
                    ${renderArmadoLinea(d, i)}
                </td>
                <td role="cell" class="venta-detalle__cantidad">
                    <div class="venta-cantidad">
                        <button type="button" data-quantity-change="-1" data-index="${i}" aria-label="Disminuir cantidad de ${esc(d.nombre)}">−</button>
                        <label class="sr-only" for="detalle-cantidad-${i}">Cantidad de ${esc(d.nombre)}</label>
                        <input id="detalle-cantidad-${i}" data-quantity-input data-index="${i}" type="number" min="1" ${atributoMaximo} step="1" inputmode="numeric" value="${d.cantidad}" aria-invalid="false" aria-describedby="detalle-cantidad-error-${i}">
                        <button type="button" data-quantity-change="1" data-index="${i}" aria-label="Aumentar cantidad de ${esc(d.nombre)}">+</button>
                    </div>
                    <p id="detalle-cantidad-error-${i}" class="erp-campo__error" aria-live="polite"></p>
                </td>
                <td role="cell" class="erp-tabla__num venta-detalle__precio" data-line-precio="${i}">${renderPrecioLinea(d)}</td>
                ${puedeDescuentos ? `<td role="cell" class="erp-tabla__num venta-detalle__descuento" data-col="descuento"${d.descuento > 0 ? '' : ' data-sin-descuento'}>${d.descuento}%</td>` : ''}
                <td role="cell" class="erp-tabla__num venta-detalle__importe" data-line-subtotal="${i}">${formatCurrency(d.subtotal)}</td>
                <td role="cell" class="venta-detalle__quitar">
                    <button type="button" class="btn-erp-ghost btn-erp-sm btn-eliminar-detalle" data-index="${i}" aria-label="Quitar ${esc(d.nombre)}">Quitar</button>
                </td>
            </tr>
        `;
        }).join('');

        resaltarFilaNueva();

        // Hidden inputs for form posting
        detallesHiddenInputs.innerHTML = '';
        detalles.forEach((d, i) => {
            const mkHidden = (name, val) => {
                const el = document.createElement('input');
                el.type = 'hidden';
                el.name = name;
                el.value = val;
                return el;
            };
            // Id de la línea persistida (sólo en edición): el servidor la usa para conservar su descuento.
            if (d.lineaId) detallesHiddenInputs.appendChild(mkHidden(`Detalles[${i}].Id`, d.lineaId));
            detallesHiddenInputs.appendChild(mkHidden(`Detalles[${i}].ProductoId`, d.productoId));
            detallesHiddenInputs.appendChild(mkHidden(`Detalles[${i}].Cantidad`, d.cantidad));
            detallesHiddenInputs.appendChild(mkHidden(`Detalles[${i}].PrecioUnitario`, d.precioUnitario));
            detallesHiddenInputs.appendChild(mkHidden(`Detalles[${i}].Descuento`, d.descuento));
            detallesHiddenInputs.appendChild(mkHidden(`Detalles[${i}].Subtotal`, d.subtotal));
            detallesHiddenInputs.appendChild(mkHidden(`Detalles[${i}].ProductoUnidadId`, d.productoUnidadId ?? ''));
            detallesHiddenInputs.appendChild(mkHidden(`Detalles[${i}].TipoArmado`, d.tipoArmado ?? ''));
            detallesHiddenInputs.appendChild(mkHidden(`Detalles[${i}].EntregaCajaCerrada`, d.entregaCajaCerrada ? 'true' : 'false'));
            detallesHiddenInputs.appendChild(mkHidden(`Detalles[${i}].EnviarADomicilio`, d.enviarADomicilio === false ? 'false' : 'true'));
        });

        renderEnvioProductos();
        renderRevisionProductos();
        actualizarResumenOperacion();
    }

    // Delete detail row
    tbodyDetalles?.addEventListener('click', function (e) {
        const quantityButton = e.target.closest('[data-quantity-change]');
        if (quantityButton) {
            const index = parseInt(quantityButton.dataset.index, 10);
            const detail = detalles[index];
            if (!detail) return;
            actualizarCantidadDetalle(index, detail.cantidad + parseInt(quantityButton.dataset.quantityChange, 10));
            return;
        }

        // Unidad física de la línea: asignar / cambiar / quitar sin borrar la línea.
        const btnAsignarUnidad = e.target.closest('[data-asignar-unidad]');
        if (btnAsignarUnidad) {
            abrirEditorUnidadLinea(parseInt(btnAsignarUnidad.dataset.asignarUnidad, 10));
            return;
        }
        const btnConfirmarUnidad = e.target.closest('[data-confirmar-unidad]');
        if (btnConfirmarUnidad) {
            aplicarUnidadLinea(parseInt(btnConfirmarUnidad.dataset.confirmarUnidad, 10));
            return;
        }
        const btnCancelarUnidad = e.target.closest('[data-cancelar-unidad]');
        if (btnCancelarUnidad) {
            renderDetalles();
            return;
        }
        const btnQuitarUnidad = e.target.closest('[data-quitar-unidad]');
        if (btnQuitarUnidad) {
            quitarUnidadLinea(parseInt(btnQuitarUnidad.dataset.quitarUnidad, 10));
            return;
        }

        const btn = e.target.closest('.btn-eliminar-detalle');
        if (!btn) return;
        const idx = parseInt(btn.dataset.index);
        detalles.splice(idx, 1);
        renderDetalles();
        invalidarVerificacionCrediticia();
        recalcularTotales();
        // El botón pulsado ya no existe: el foco sigue en la línea que ocupó su lugar o en el buscador.
        (tbodyDetalles.querySelector(`.btn-eliminar-detalle[data-index="${Math.min(idx, detalles.length - 1)}"]`) || inputBuscarProducto)?.focus();
    });

    // Entrega: qué productos de la venta viajan a domicilio (default: todos). Es una marca por
    // línea (Detalles[i].EnviarADomicilio); no cambia totales ni stock. Siempre debe quedar al menos
    // uno marcado: el servidor lo vuelve a validar.
    function renderEnvioProductos() {
        const lista = document.getElementById('envio-productos-lista');
        if (!lista) return;
        if (detalles.length === 0) {
            lista.innerHTML = '';
            return;
        }
        lista.innerHTML = detalles.map((d, i) => `
            <label class="erp-opcion" for="envio-producto-${i}">
                <input type="checkbox" id="envio-producto-${i}" data-envio-producto="${i}" ${d.enviarADomicilio === false ? '' : 'checked'}>
                <span>${d.cantidad} × ${esc(d.nombre)}</span>
            </label>`).join('');
    }

    document.getElementById('envio-productos-lista')?.addEventListener('change', function (e) {
        const check = e.target.closest('[data-envio-producto]');
        if (!check) return;
        const idx = parseInt(check.dataset.envioProducto, 10);
        const aviso = document.getElementById('envio-productos-aviso');
        if (aviso) aviso.classList.add('hidden');
        if (!check.checked && detalles.filter((d, i) => i !== idx && d.enviarADomicilio !== false).length === 0) {
            // No se puede quitar el último producto del envío.
            check.checked = true;
            if (aviso) aviso.classList.remove('hidden');
            return;
        }
        detalles[idx].enviarADomicilio = check.checked;
        const oculto = detallesHiddenInputs?.querySelector(`[name="Detalles[${idx}].EnviarADomicilio"]`);
        if (oculto) oculto.value = check.checked ? 'true' : 'false';
    });

    // Tipo de envío elegido (null si no está tildado o no eligió tipo).
    function leerTipoEnvioSeleccionado() {
        if (!document.getElementById('chk-tiene-envio')?.checked) return null;
        return parseInt(document.getElementById('envio-tipo')?.value, 10) || null;
    }

    function publicarTotales(resultado) {
        document.dispatchEvent(new CustomEvent('venta:totales', {
            detail: { resultado, detalles: detalles.slice() }
        }));
    }

    // D-06: se aceptaron los precios vigentes. El servidor los usa igual al guardar; acá solo se actualiza lo que se ve.
    document.addEventListener('venta:importes-aceptados', (e) => {
        (e.detail?.cambios || []).filter((c) => c.productoId).forEach((c) => {
            detalles.filter((d) => Number(d.productoId) === c.productoId).forEach((d) => {
                d[d.precioBaseArs != null ? 'precioBaseArs' : 'precioUnitario'] = Number(c.nuevo);
                d.subtotal = calcularSubtotalLinea(d.precioUnitario, d.cantidad, d.descuento);
            });
        });
        renderDetalles();
        recalcularTotales();
    });

    // Cada recálculo dispara un POST; si dos se solapan (p. ej. al cargar la página el init y el evento
    // de envío), sólo la respuesta del último pedido puede pintar: una anterior llegaría tarde y pisaría
    // el resultado correcto con totales desactualizados.
    let recalculoSeq = 0;

    async function recalcularTotales() {
        const seq = ++recalculoSeq;

        if (detalles.length === 0) {
            ultimoResultadoTotales = null;
            actualizarTotalesUI(0, 0, 0, 0);
            validarDescuentoGeneral(null);
            publicarTotales(null);
            return;
        }

        try {
            const tarjetaId = parseInt(selectTarjeta?.value) || null;
            const planId = planParaCalcularTotales();
            const body = {
                detalles: detalles.map(d => ({
                    lineaId: d.lineaId ?? null,
                    productoId: d.productoId,
                    cantidad: d.cantidad,
                    // Fase 4.9: siempre el precio en pesos del catálogo; en USD el servidor lo lleva a la cotización del pacto.
                    precioUnitario: d.precioBaseArs ?? d.precioUnitario,
                    descuento: d.descuento,
                    tipoArmado: d.tipoArmado ?? null,
                    entregaCajaCerrada: !!d.entregaCajaCerrada
                })),
                // El descuento guardado se conserva: lo cambia solo quien edita el campo. Sin el permiso no se envía y lo repone el servidor.
                descuentoGeneral: descuentoGeneralPedido(),
                descuentoEsPorcentaje: false,
                descuentosNoMostrados: !!document.querySelector('#venta-form [name="DescuentosNoMostrados"]'),
                // Venta en edición: sin ventas.discount el servidor aplica los descuentos persistidos
                // de esta venta para que los totales coincidan con lo que va a guardar Edit.
                ventaId: window.ventaInicial?.id ?? null,
                tipoPago: parseInt(selectTipoPago?.value) || 0,
                tarjetaId: tarjetaId,
                configuracionPagoPlanId: planId,
                tipoEnvio: leerTipoEnvioSeleccionado(),
                monedaComercial: leerMonedaComercial()
            };

            const result = await postJson('/api/ventas/CalcularTotalesVenta', body);
            if (seq !== recalculoSeq) return;
            ultimoResultadoTotales = result;
            aplicarPreciosMoneda(result, body.monedaComercial);
            sincronizarSubtotalesDesdeBackend(result);
            actualizarTotalesUI(result.subtotal, result.descuentoGeneralAplicado, result.iva, result.total, result);
            validarDescuentoGeneral(result);
            aplicarLimiteCuotasSinInteres(result.maxCuotasSinInteresEfectivo ?? null, result.cuotasSinInteresLimitadasPorProducto ?? false);
            publicarTotales(result);
        } catch {
            if (seq !== recalculoSeq) return;
            ultimoResultadoTotales = null;
            // Fallback visual only: do not infer IVA in the UI.
            const total = detalles.reduce((acc, d) => acc + d.subtotal, 0);
            actualizarTotalesUI(total, 0, 0, total);
            publicarTotales(null);
        }

        renderRevisionProductos();
        verificarElegibilidadAuto();
    }

    function descuentoGeneralPedido() {
        const importe = parseFloat(campoDescuentoGeneral?.value);
        return importe > 0 ? importe : 0;
    }

    // El cálculo recorta un descuento mayor que los productos y el guardado lo rechaza: se avisa junto al campo, sin cambiar lo escrito.
    function validarDescuentoGeneral(result) {
        if (!campoDescuentoGeneral) return;
        const aplicado = Number(result?.descuentoGeneralAplicado) || 0;
        const excede = detalles.length > 0 && descuentoGeneralPedido() - aplicado > 0.005;
        const mensaje = excede ? `El descuento no puede superar el importe de los productos: ${formatCurrency(aplicado)}.` : '';
        campoDescuentoGeneral.setCustomValidity(mensaje);
        const error = $('#txt-descuento-general-error');
        if (error) error.textContent = mensaje;
        if (excede) campoDescuentoGeneral.setAttribute('aria-invalid', 'true');
        else campoDescuentoGeneral.removeAttribute('aria-invalid');
    }

    campoDescuentoGeneral?.addEventListener('change', () => {
        if (window.montoSinCorregir?.(campoDescuentoGeneral)) return;
        renderRevisionProductos();
        invalidarVerificacionCrediticia();
        recalcularTotales();
    });

    // Plan de pago que viaja en el cálculo de totales. Al abrir Editar, los reseteos del selector de planes vacían el campo
    // oculto antes de reaplicar el plan guardado: sin este respaldo salían pedidos sin plan, que el servidor rechaza con 400
    // («Debe seleccionar un plan de pago para el medio elegido.») y dejaban errores en la consola. El respaldo vale solo
    // mientras el plan guardado siga pendiente y con el mismo medio y la misma tarjeta con que se guardó.
    function planParaCalcularTotales() {
        const elegido = parseInt(hdnConfiguracionPagoPlanId?.value) || null;
        if (elegido) return elegido;
        if (planGuardadoPendiente
            && (selectTipoPago?.value || '') === tipoPagoDelPlanGuardado
            && (selectTarjeta?.value || '') === tarjetaDelPlanGuardado) {
            return parseInt(planGuardadoPendiente) || null;
        }
        return null;
    }

    // Fase 4.9: moneda de la venta (0 = ARS, 1 = USD). Sin selector, la del campo oculto (o pesos).
    function leerMonedaComercial() {
        const elegido = document.querySelector('[data-moneda-comercial-opcion]:checked')
            ?? document.querySelector('input[name="MonedaComercial"][type="hidden"]');
        return parseInt(elegido?.value, 10) === 1 ? 1 : 0;
    }

    // Fase 4.9: en USD los precios de las líneas son los que calculó el servidor con la cotización del pacto (los publicados en USD se
    // respetan al centavo, VP-03); se postean ésos para que el guardado no los tome como un cambio de importes. Al volver a pesos se
    // restituye el precio del catálogo. El equivalente en US$ de cada línea es informativo.
    function aplicarPreciosMoneda(result, moneda) {
        const lineas = Array.isArray(result?.moneda?.lineas) ? result.moneda.lineas : [];
        const enUsd = moneda === 1 && result?.moneda?.disponible === true;
        detalles.forEach((detalle, i) => {
            const linea = lineas[i];
            if (enUsd && linea && linea.productoId === detalle.productoId) {
                if (detalle.precioBaseArs == null) detalle.precioBaseArs = detalle.precioUnitario;
                detalle.precioUnitario = Number(linea.precioUnitarioPesos);
            } else if (detalle.precioBaseArs != null) {
                detalle.precioUnitario = detalle.precioBaseArs;
                delete detalle.precioBaseArs;
            }
            detalle.precioUnitarioUsd = linea && Number.isFinite(Number(linea.precioUnitarioUsd)) ? Number(linea.precioUnitarioUsd) : null;
            const calculado = result?.detalles?.[i];
            if (Number.isFinite(Number(calculado?.subtotal))) detalle.subtotal = Number(calculado.subtotal);

            const celdaPrecio = tbodyDetalles?.querySelector(`[data-line-precio="${i}"]`);
            if (celdaPrecio) celdaPrecio.innerHTML = renderPrecioLinea(detalle);
            const celdaSubtotal = tbodyDetalles?.querySelector(`[data-line-subtotal="${i}"]`);
            if (celdaSubtotal) celdaSubtotal.textContent = formatCurrency(detalle.subtotal);
            const precioOculto = detallesHiddenInputs?.querySelector(`[name="Detalles[${i}].PrecioUnitario"]`);
            if (precioOculto) precioOculto.value = detalle.precioUnitario;
            const subtotalOculto = detallesHiddenInputs?.querySelector(`[name="Detalles[${i}].Subtotal"]`);
            if (subtotalOculto) subtotalOculto.value = detalle.subtotal;
        });
    }

    // En una venta pactada en dólares, el precio en US$ de la línea; en una en pesos, su equivalente informativo («≈», tanda de permisos de
    // dólares L5). Los dos los calculó el servidor (venta:totales).
    function renderPrecioLinea(detalle) {
        const prefijo = leerMonedaComercial() === 1 ? '' : '≈ ';
        const usd = Number.isFinite(detalle.precioUnitarioUsd)
            ? `<div class="venta-linea__dato" data-moneda-fija>${prefijo}US$ ${new Intl.NumberFormat('es-AR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(detalle.precioUnitarioUsd)}</div>`
            : '';
        return `${formatCurrency(detalle.precioUnitario)}<span class="venta-detalle__cada-uno"> c/u</span>${usd}`;
    }

    document.addEventListener('change', (event) => {
        if (event.target?.matches?.('[data-moneda-comercial-opcion]')) recalcularTotales();
    });

    // Sin ventas.discount el navegador no conoce el descuento de las líneas persistidas: el subtotal
    // por línea (importe final, no el descuento) viene del preview del servidor, en el mismo orden.
    function sincronizarSubtotalesDesdeBackend(result) {
        if (puedeDescuentos || !Array.isArray(result?.detalles)) return;
        result.detalles.forEach((calculado, i) => {
            const detalle = detalles[i];
            if (!detalle || !Number.isFinite(Number(calculado?.subtotal))) return;
            detalle.subtotal = Number(calculado.subtotal);
            const celda = tbodyDetalles?.querySelector(`[data-line-subtotal="${i}"]`);
            if (celda) celda.textContent = formatCurrency(detalle.subtotal);
        });
    }

    function aplicarLimiteCuotasSinInteres(maxEfectivo, limitadoPorProducto) {
        limiteCuotasExistente = normalizarLimiteCuotas(maxEfectivo);
        cuotasLimitadasPorReglaExistente = Boolean(limitadoPorProducto && limiteCuotasExistente != null);
        aplicarLimiteCuotasTarjeta();
    }

    function setValorMonetario(el, texto) {
        if (el && el.textContent !== texto) el.textContent = texto;
    }

    function actualizarTotalesUI(subtotal, descuento, iva, total, backendResult) {
        const recargoDebito = Number(backendResult?.recargoDebitoAplicado) || 0;
        const porcentajeRecargoDebito = Number(backendResult?.porcentajeRecargoDebitoAplicado) || 0;
        const planGlobalSeleccionado = tienePlanGlobalSeleccionado();
        const totalConAjustePagoGlobal = backendResult?.totalConAjustePagoGlobal;
        const totalConAjusteItems = backendResult?.totalConAjusteItems;
        const totalBase = totalConAjustePagoGlobal ?? totalConAjusteItems ?? total;
        const totalDisplay = !planGlobalSeleccionado && recargoDebito > 0
            ? totalBase + recargoDebito
            : (!planGlobalSeleccionado ? (backendResult?.totalConRecargoDebito ?? totalBase) : totalBase);

        setValorMonetario(totalSubtotal, formatCurrency(subtotal));
        setValorMonetario(totalDescuento, `-${formatCurrency(descuento)}`);
        setValorMonetario(totalIva, formatCurrency(iva));
        if (totalFinal) {
            setValorMonetario(totalFinal, formatCurrency(totalDisplay));
            // Total a cobrar como número, para compararlo con el importe del cheque sin interpretar el texto.
            totalFinal.dataset.valor = String(Number.isFinite(totalDisplay) ? totalDisplay : 0);
        }

        if (hdnSubtotal) hdnSubtotal.value = subtotal.toFixed(2);
        if (hdnIva) hdnIva.value = iva.toFixed(2);
        if (hdnTotal) hdnTotal.value = totalBase.toFixed(2);
        actualizarResumenOperacion();

        const tarjetaRecargo = $('#tarjeta-recargo');
        if (tarjetaRecargo && recargoDebito > 0) {
            recargoDebitoPreview = {
                monto: recargoDebito,
                porcentaje: porcentajeRecargoDebito
            };
            tarjetaRecargo.textContent = formatRecargoDebitoPreview(recargoDebitoPreview);
        } else {
            recargoDebitoPreview = null;
        }

        if (planGlobalSeleccionado) {
            actualizarResumenTarjetaDesdePlanGlobal(backendResult);
        }

    }

    // ── 5b. Nota de crédito como medio de pago (H4-E2) ─────────────────
    // Notas vigentes del cliente elegido. El selector de "Forma de pago" ofrece "Nota de crédito" solo si el cliente
    // tiene alguna; el backend revalida todo (cliente, estado, vencimiento, saldo >= total) al guardar y al confirmar.
    function formatearMontoNc(valor) {
        return Number(valor).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' });
    }

    function sincronizarOpcionNotaCredito() {
        if (!selectTipoPago) return;
        const opcion = Array.from(selectTipoPago.options).find(o => o.value === TIPO_PAGO.NotaCredito);
        const seleccionada = selectTipoPago.value === TIPO_PAGO.NotaCredito;
        if (notasCreditoCliente.length > 0 || seleccionada) {
            if (!opcion) {
                const opt = document.createElement('option');
                opt.value = TIPO_PAGO.NotaCredito;
                opt.textContent = 'Nota de crédito';
                selectTipoPago.appendChild(opt);
            }
        } else if (opcion) {
            opcion.remove();
        }
    }

    function actualizarAvisoNotaCredito() {
        if (!selectNotaCredito || !avisoNotaCredito) return;
        const total = parseFloat(hdnTotal?.value) || 0;
        const id = parseInt(selectNotaCredito.value);
        const nota = notasCreditoCliente.find(n => n.id === id);
        let mensaje = '';
        if (!hdnClienteId?.value) {
            mensaje = 'Elegí primero el cliente: la nota de crédito tiene que ser suya.';
        } else if (notasCreditoCliente.length === 0) {
            mensaje = 'El cliente no tiene notas de crédito disponibles.';
        } else if (nota && total > 0 && nota.montoDisponible + 0.005 < total) {
            mensaje = `La nota no alcanza: tiene ${formatearMontoNc(nota.montoDisponible)} y la venta es de ${formatearMontoNc(total)}. Elegí otra nota u otra forma de pago.`;
        }
        avisoNotaCredito.textContent = mensaje;
        mensaje ? show(avisoNotaCredito) : hide(avisoNotaCredito);
    }

    async function cargarNotasCreditoCliente() {
        const clienteId = parseInt(hdnClienteId?.value);
        const previa = selectNotaCredito?.value || selectNotaCredito?.dataset.valorInicial || '';
        notasCreditoCliente = [];
        if (clienteId > 0) {
            try {
                const data = await fetchJson('/api/ventas/NotasCreditoCliente?clienteId=' + encodeURIComponent(clienteId));
                notasCreditoCliente = (Array.isArray(data) ? data : []).map(n => ({
                    id: Number(getProp(n, 'id', 'Id')),
                    numero: getProp(n, 'numero', 'Numero') || '',
                    montoDisponible: Number(getProp(n, 'montoDisponible', 'MontoDisponible')) || 0
                }));
            } catch { notasCreditoCliente = []; }
        }
        if (selectNotaCredito) {
            selectNotaCredito.replaceChildren();
            const vacio = document.createElement('option');
            vacio.value = '';
            vacio.textContent = 'Elegí una nota de crédito';
            selectNotaCredito.appendChild(vacio);
            notasCreditoCliente.forEach(n => {
                const opt = document.createElement('option');
                opt.value = String(n.id);
                opt.textContent = `${n.numero} · disponible ${formatearMontoNc(n.montoDisponible)}`;
                selectNotaCredito.appendChild(opt);
            });
            if (notasCreditoCliente.some(n => String(n.id) === String(previa))) {
                selectNotaCredito.value = String(previa);
            } else if (notasCreditoCliente.length === 1 && selectTipoPago?.value === TIPO_PAGO.NotaCredito) {
                selectNotaCredito.value = String(notasCreditoCliente[0].id);
            }
        }
        sincronizarOpcionNotaCredito();
        actualizarAvisoNotaCredito();
    }

    selectNotaCredito?.addEventListener('change', actualizarResumenOperacion);

    // ── 6. Payment Type Switch ────────────────────────────────────────
    selectTipoPago?.addEventListener('change', onTipoPagoChange);

    function esTipoPagoTarjeta(tipoPago) {
        return tipoPago === TIPO_PAGO.TarjetaCredito || tipoPago === TIPO_PAGO.TarjetaDebito;
    }

    function esTipoPagoUnPago(tipoPago) {
        return tipoPago === TIPO_PAGO.Efectivo || tipoPago === TIPO_PAGO.Transferencia;
    }

    function esTipoPagoConPlanes(tipoPago) {
        return tipoPago === TIPO_PAGO.TarjetaCredito ||
               tipoPago === TIPO_PAGO.TarjetaDebito ||
               tipoPago === TIPO_PAGO.MercadoPago;
    }

    function esTipoPagoCredito(tipoPago) {
        return tipoPago === TIPO_PAGO.CreditoPersonal ||
               tipoPago === TIPO_PAGO.CuentaCorriente;
    }

    function onTipoPagoChange(esInicializacion) {
        // Al cargar la página (edición o re-render tras error) este handler se llama para
        // sincronizar los paneles con el TipoPago ya guardado, no porque el operador haya
        // cambiado nada. Invalidar acá pisaba la semilla real del servidor
        // (Model.CreditoConfigurado / venta-form[data-credito-configurado]) apenas
        // cargaba la página, dejando «Revisar» bloqueado aunque el crédito ya estuviera
        // configurado. Sólo se invalida en un cambio genuino del selector.
        // Comparación estricta: el listener nativo ('change', onTipoPagoChange) invoca
        // esta función con el Event como primer argumento, que es truthy pero no === true.
        if (esInicializacion !== true) {
            invalidarVerificacionCrediticia();
        }

        const val = selectTipoPago.value;

        const isTarjeta = esTipoPagoTarjeta(val);
        const isCheque = val === TIPO_PAGO.Cheque;
        const isCredito = esTipoPagoCredito(val);

        // Individual sub-panels toggle
        isTarjeta ? show(panelTarjeta) : hide(panelTarjeta);
        isCheque ? show(panelCheque) : hide(panelCheque);
        val === TIPO_PAGO.NotaCredito ? show(panelNotaCredito) : hide(panelNotaCredito);
        if (val === TIPO_PAGO.NotaCredito) actualizarAvisoNotaCredito();
        // Crédito personal se resuelve en este mismo paso, debajo de la forma de pago. Cuenta corriente muestra solo el cupo.
        isCredito ? show(panelCredito) : hide(panelCredito);
        const planCredito = $('#venta-credito-plan');
        val === TIPO_PAGO.CreditoPersonal ? show(planCredito) : hide(planCredito);
        if (!isTarjeta) hide(panelTarjetaResumen);

        // Plan selector reset: always clear on payment type change, re-populated below
        limpiarSelectorPlanesPago();
        tarjetaInfoCache = [];

        // Fetch card info if needed
        if (isTarjeta && configuracionPagosGlobalDisponible) {
            cargarTarjetasActivas();
        } else if (isTarjeta && tarjetaInfoCache.length === 0) {
            cargarTarjetasActivas();
        } else if (isTarjeta) {
            poblarDatosTarjetaSeleccionada();
        } else if (val === TIPO_PAGO.MercadoPago) {
            if (hdnTarjetaNombre) hdnTarjetaNombre.value = 'Mercado Pago';
            if (hdnTarjetaTipo) hdnTarjetaTipo.value = TIPO_TARJETA.Debito;
        } else {
            limpiarDatosTarjetaSeleccionada();
        }

        if (!isTarjeta && configuracionPagosGlobalDisponible) {
            renderPlanesGlobalesSeleccionados();
        }

        aplicarLimiteCuotasTarjeta();
        actualizarResumenOperacion();
        renderDetalles();
        verificarElegibilidadAuto();

        // Efectivo/Transferencia llevan el descuento o recargo de su plan de 1 pago, que calcula el servidor (H10, D4): al
        // entrar o salir de esos medios el total se recalcula. Los medios que exigen elegir un plan lo recalculan al elegirlo.
        const unPagoAhora = esTipoPagoUnPago(val);
        if (esInicializacion !== true && (unPagoAhora || (tipoPagoUnPagoPrevio && !esTipoPagoConPlanes(val)))) {
            recalcularTotales();
        }
        tipoPagoUnPagoPrevio = unPagoAhora;
    }

    // ── 7. Card Payment ───────────────────────────────────────────────
    async function cargarTarjetasActivas() {
        if (configuracionPagosGlobalDisponible) {
            const medio = getMedioGlobalSeleccionado();
            tarjetaInfoCache = (medio?.tarjetas || []).map(t => ({
                id: Number(t.id),
                nombre: t.nombre,
                tipo: t.tipoTarjeta,
                tipoTarjeta: t.tipoTarjeta,
                permiteCuotas: (t.planesEspecificos || []).length > 0 || (medio?.planesGenerales || []).length > 0,
                cantidadMaximaCuotas: Math.max(
                    1,
                    ...(medio?.planesGenerales || []).map(p => Number(getProp(p, 'cantidadCuotas', 'CantidadCuotas')) || 1),
                    ...(t.planesEspecificos || []).map(p => Number(getProp(p, 'cantidadCuotas', 'CantidadCuotas')) || 1))
            }));
            poblarSelectTarjetasGlobales(tarjetaInfoCache);
            poblarDatosTarjetaSeleccionada();
            return tarjetaInfoCache;
        }

        if (tarjetaInfoCache.length > 0) {
            return tarjetaInfoCache;
        }

        try {
            tarjetaInfoCache = await fetchJson('/api/ventas/GetTarjetasActivas');
            poblarDatosTarjetaSeleccionada();
        } catch { /* tarjetas already loaded from ViewBag */ }

        return tarjetaInfoCache;
    }

    function poblarSelectTarjetasGlobales(tarjetas) {
        if (!selectTarjeta) return;

        const selectedBefore = selectTarjeta.value;
        selectTarjeta.replaceChildren();

        const empty = document.createElement('option');
        empty.value = '';
        empty.textContent = tarjetas.length === 0 ? 'No hay tarjetas activas' : 'Elegí la tarjeta';
        selectTarjeta.appendChild(empty);

        tarjetas.forEach(tarjeta => {
            const opt = document.createElement('option');
            opt.value = String(tarjeta.id);
            opt.textContent = tarjeta.nombre;
            selectTarjeta.appendChild(opt);
        });

        if (tarjetas.some(t => String(t.id) === selectedBefore)) {
            selectTarjeta.value = selectedBefore;
        }
    }

    function limpiarDatosTarjetaSeleccionada() {
        if (hdnTarjetaNombre) hdnTarjetaNombre.value = '';
        if (hdnTarjetaTipo) hdnTarjetaTipo.value = '';
        if (hdnConfiguracionPagoPlanId) hdnConfiguracionPagoPlanId.value = '';
        limpiarSelectorPlanesPago();
    }

    function limpiarSelectorPlanesPago() {
        planesDisponibles = [];
        if (hdnConfiguracionPagoPlanId) hdnConfiguracionPagoPlanId.value = '';
        if (listaPlanesPago) listaPlanesPago.replaceChildren();
        hide(panelPlanesPago);
        if (campoCuotasTarjeta) campoCuotasTarjeta.hidden = false;
    }

    function formatearEtiquetaPlan(plan) {
        const cuotas = plan.cantidadCuotas ?? getProp(plan, 'cantidadCuotas', 'CantidadCuotas');
        const ajuste = parseFloat(getProp(plan, 'ajustePorcentaje', 'AjustePorcentaje') ?? 0);
        const label = cuotas === 1 ? '1 pago' : `${cuotas} cuotas`;
        if (ajuste === 0) return `${label}, sin recargo`;
        return `${label}, ${formatPercent(ajuste)}% de ${ajuste > 0 ? 'recargo' : 'descuento'}`;
    }

    function renderSelectorPlanesPago(planes, options = {}) {
        const tipoPago = selectTipoPago?.value;
        if (!esTipoPagoConPlanes(tipoPago)) {
            limpiarSelectorPlanesPago();
            return;
        }

        if (!listaPlanesPago) return;

        planesDisponibles = planes || [];
        listaPlanesPago.replaceChildren();
        // Con planes se elige el plan: la cantidad de cuotas sale de él y su campo sobra.
        if (campoCuotasTarjeta) campoCuotasTarjeta.hidden = planesDisponibles.length > 0;

        if (planesDisponibles.length === 0) {
            const empty = document.createElement('p');
            empty.className = 'erp-campo__ayuda';
            empty.textContent = 'No hay planes cargados para esta forma de pago.';
            listaPlanesPago.appendChild(empty);
            options.mostrarVacio ? show(panelPlanesPago) : hide(panelPlanesPago);
            return;
        }

        planesDisponibles.forEach(plan => {
            const planId = getProp(plan, 'id', 'Id');
            const etiqueta = formatearEtiquetaPlan(plan);
            const obs = getProp(plan, 'observaciones', 'Observaciones');

            const btn = document.createElement('button');
            btn.type = 'button';
            btn.role = 'radio';
            btn.setAttribute('aria-checked', 'false');
            btn.dataset.planId = planId;
            btn.tabIndex = -1;
            btn.className = 'plan-pago-btn';
            btn.setAttribute('aria-label', etiqueta + (obs ? '. ' + obs : ''));

            const spanLabel = document.createElement('span');
            spanLabel.textContent = etiqueta;
            btn.appendChild(spanLabel);

            if (obs) {
                const spanObs = document.createElement('span');
                spanObs.className = 'erp-campo__ayuda';
                spanObs.textContent = obs;
                btn.appendChild(spanObs);
            }

            btn.addEventListener('click', () => {
                planGuardadoPendiente = '';
                seleccionarPlan(planId, btn);
            });
            listaPlanesPago.appendChild(btn);
        });

        const planSeleccionado = hdnConfiguracionPagoPlanId?.value;
        const buscarPlan = (id) => listaPlanesPago.querySelector(`.plan-pago-btn[data-plan-id="${id}"]`);
        // Sin plan elegido: en edición se reaplica el plan guardado si existe entre los disponibles; si no,
        // el primero (comportamiento de siempre).
        const btnSeleccionado = planSeleccionado
            ? buscarPlan(planSeleccionado)
            : ((planGuardadoPendiente && buscarPlan(planGuardadoPendiente))
                || listaPlanesPago.querySelector('.plan-pago-btn'));
        if (btnSeleccionado) {
            seleccionarPlan(btnSeleccionado.dataset.planId, btnSeleccionado);
        }

        show(panelPlanesPago);
    }

    function seleccionarPlan(planId, btnActivo) {
        if (hdnConfiguracionPagoPlanId) hdnConfiguracionPagoPlanId.value = planId ? String(planId) : '';

        const plan = planesDisponibles.find(p => Number(p.id ?? getProp(p, 'id', 'Id')) === Number(planId));
        const cuotas = Number(plan?.cantidadCuotas ?? getProp(plan, 'cantidadCuotas', 'CantidadCuotas')) || 1;
        if (selectCuotasTarjeta) {
            selectCuotasTarjeta.value = String(cuotas);
        }

        listaPlanesPago?.querySelectorAll('.plan-pago-btn').forEach(btn => {
            const activo = btn === btnActivo;
            btn.setAttribute('aria-checked', activo ? 'true' : 'false');
            btn.tabIndex = activo ? 0 : -1;
        });

        recalcularTotales();
    }

    // Teclado de un grupo de opciones: las flechas eligen el plan anterior o el siguiente.
    listaPlanesPago?.addEventListener('keydown', (event) => {
        const paso = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[event.key];
        if (!paso) return;
        const botones = Array.from(listaPlanesPago.querySelectorAll('.plan-pago-btn'));
        const actual = botones.indexOf(document.activeElement);
        if (actual < 0) return;
        event.preventDefault();
        const destino = botones[(actual + paso + botones.length) % botones.length];
        destino.focus();
        destino.click();
    });

    function poblarDatosTarjetaSeleccionada() {
        const tarjetaId = parseInt(selectTarjeta?.value);
        if (!tarjetaId) {
            limpiarDatosTarjetaSeleccionada();
            return null;
        }

        const info = tarjetaInfoCache.find(t => Number(t.id) === tarjetaId);
        if (!info) {
            limpiarDatosTarjetaSeleccionada();
            return null;
        }

        if (hdnTarjetaNombre) hdnTarjetaNombre.value = info.nombre || '';
        if (hdnTarjetaTipo) hdnTarjetaTipo.value = info.tipo ?? info.tipoTarjeta ?? '';
        renderPlanesGlobalesSeleccionados();
        return info;
    }

    selectTarjeta?.addEventListener('change', async function () {
        planGuardadoPendiente = '';
        condicionesProductoCache.clear();
        const tarjetaId = parseInt(this.value);
        if (!tarjetaId) {
            limpiarDatosTarjetaSeleccionada();
            renderPlanesGlobalesSeleccionados();
            hide(panelTarjetaResumen);
            limiteCuotasExistente = null;
            cuotasLimitadasPorReglaExistente = false;
            if (panelAvisoCuotasSinInteres) hide(panelAvisoCuotasSinInteres);
            return;
        }

        let info = poblarDatosTarjetaSeleccionada();
        if (!info) {
            await cargarTarjetasActivas();
            info = poblarDatosTarjetaSeleccionada();
        }

        if (configuracionPagosGlobalDisponible) {
            renderPlanesGlobalesSeleccionados();
        } else {
            repoblarCuotasTarjeta(info);
        }

        // Refresh totals with the new tarjetaId so informational cuotas data stays current.
        await recalcularTotales();
        calcularCuotasTarjeta();
    });

    selectCuotasTarjeta?.addEventListener('change', function () {
        if (!configuracionPagosGlobalDisponible || planesDisponibles.length === 0) {
            calcularCuotasTarjeta();
            return;
        }

        const cuotas = parseInt(selectCuotasTarjeta?.value) || 1;
        const plan = planesDisponibles.find(p => {
            const cantidad = Number(p.cantidadCuotas ?? getProp(p, 'cantidadCuotas', 'CantidadCuotas')) || 1;
            return cantidad === cuotas;
        });

        if (plan) {
            const planId = getProp(plan, 'id', 'Id');
            const btn = listaPlanesPago?.querySelector(`.plan-pago-btn[data-plan-id="${planId}"]`);
            seleccionarPlan(planId, btn);
            return;
        }

        actualizarResumenTarjetaDesdePlanGlobal(ultimoResultadoTotales);
    });

    async function calcularCuotasTarjeta() {
        if (tienePlanGlobalSeleccionado()) {
            actualizarResumenTarjetaDesdePlanGlobal(ultimoResultadoTotales);
            return;
        }

        const tarjetaId = parseInt(selectTarjeta?.value);
        const cuotas = parseInt(selectCuotasTarjeta?.value) || 1;
        const total = parseFloat(hdnTotal?.value) || 0;

        if (!tarjetaId || total <= 0) { hide(panelTarjetaResumen); return; }

        try {
            const data = await fetchJson(`/api/ventas/CalcularCuotasTarjeta?tarjetaId=${tarjetaId}&monto=${total}&cuotas=${cuotas}`);

            $('#tarjeta-monto-cuota').textContent = formatCurrency(data.montoCuota);
            $('#tarjeta-total-interes').textContent = formatCurrency(data.montoTotal);

            if (recargoDebitoPreview?.monto > 0) {
                $('#tarjeta-recargo').textContent = formatRecargoDebitoPreview(recargoDebitoPreview);
            } else {
                const recargo = total > 0 ? ((data.montoTotal - total) / total * 100).toFixed(1) : 0;
                $('#tarjeta-recargo').textContent = `${recargo}%`;
            }

            show(panelTarjetaResumen);
        } catch {
            hide(panelTarjetaResumen);
        }
    }

    function actualizarResumenTarjetaDesdePlanGlobal(result) {
        const plan = getPlanGlobalSeleccionado();
        if (!plan || !result) {
            hide(panelTarjetaResumen);
            return;
        }

        const totalPlan = Number(result.totalConAjustePagoGlobal ?? result.total);
        const montoCuota = Number(result.valorCuotaPagoGlobal) || 0;
        const ajuste = Number(result.ajustePagoGlobalAplicado) || 0;
        const porcentaje = Number(result.porcentajeAjustePagoGlobalAplicado) || 0;

        // Un pago sin ajuste no agrega nada a lo que ya dice «Total a cobrar».
        if (Number(plan.cantidadCuotas) === 1 && porcentaje === 0) {
            hide(panelTarjetaResumen);
            return;
        }

        const montoCuotaEl = $('#tarjeta-monto-cuota');
        const totalInteresEl = $('#tarjeta-total-interes');
        const recargoEl = $('#tarjeta-recargo');

        if (montoCuotaEl) montoCuotaEl.textContent = formatCurrency(montoCuota);
        if (totalInteresEl) totalInteresEl.textContent = formatCurrency(totalPlan);
        if (recargoEl) {
            const labelAjuste = porcentaje === 0
                ? 'Sin recargo'
                : `${ajuste >= 0 ? '+' : '-'}${formatCurrency(Math.abs(ajuste))} (${porcentaje >= 0 ? '+' : '-'}${formatPercent(porcentaje)}%)`;
            recargoEl.textContent = labelAjuste;
        }

        show(panelTarjetaResumen);
    }

    // ── 8. Credit Personal ────────────────────────────────────────────
    // El crédito se genera automáticamente por el sistema según el cupo del cliente.
    // No hay selección de crédito existente. El cupo y el resultado se muestran una sola vez, en «Crédito del cliente».

    // ── 9. Credit Verification (Crédito Personal Workflow) ───────────
    // State for credit verification
    let ultimaPrevalidacion = null;
    let excepcionActiva = false;
    let verificacionAutoKey = null;

    const RESULTADO_PREVAL = { Aprobable: 0, RequiereAutorizacion: 1, NoViable: 2 };
    // Models/Enums/TipoDocumentoCliente.cs
    const TIPO_DOC_CLIENTE = [[1, 'DNI'], [2, 'Recibo de sueldo'], [3, 'Servicio'], [6, 'Constancia de CUIL'], [8, 'Veraz'], [99, 'Otro']];

    function resetVerificacion() {
        hide($('#panel-resultado-verificacion'));
        hide($('#panel-motivos'));
        hide($('#panel-alerta-mora'));
        hide($('#panel-documentacion-faltante'));
        hide($('#panel-cupo-insuficiente'));
        ultimaPrevalidacion = null;
    }

    function esPrevalidacionExceptuable(data) {
        if (!data) return false;
        // H5: "Aplicar Excepción" es la excepción DOCUMENTAL (ver copy fijo del panel activo,
        // "Se omitirán los requisitos de documentación"); mostrarla sólo por resultado !==
        // Aprobable la ofrecía también frente a mora/BCRA/cupo sin ningún requisito documental
        // pendiente, donde no resuelve nada. Requiere evidencia real de documentación faltante
        // o vencida.
        return data.resultado !== RESULTADO_PREVAL.Aprobable && data.documentacionCompleta === false;
    }

    // H5 (alcance): la excepción documental sólo omite documentación. Si además hay un motivo
    // de otra categoría (Cupo=2, Mora=3, EstadoCliente=4, Configuracion=5, Punitorio=6 — ver
    // CategoriaMotivo), esa condición persiste aunque se aplique la excepción; se lo aclara para
    // no sugerir un alcance mayor al real.
    function tieneOtrasCondicionesPendientes(data) {
        return (data?.motivos || []).some((m) => m.categoria !== 1);
    }

    function actualizarDisponibilidadExcepcion(data) {
        resetExcepcionCrediticia();

        if (esPrevalidacionExceptuable(data)) {
            show($('#panel-excepcion-crediticia'));
            show($('#panel-excepcion-inactiva'));
        }
    }

    function invalidarVerificacionCrediticia() {
        creditoCupoDisponible = null;
        verificacionAutoKey = null;
        resetVerificacion();
        resetExcepcionCrediticia();
        clearFeedback();
        document.dispatchEvent(new CustomEvent('venta:credito-validado', {
            detail: { aprobado: false, configurado: false }
        }));
    }

    function resetExcepcionCrediticia() {
        excepcionActiva = false;
        restaurarEstadoSinExcepcion();

        const hdnExcepcion = $('#hdn-aplicar-excepcion');
        if (hdnExcepcion) hdnExcepcion.value = 'false';

        const txtMotivo = $('#txt-excepcion-documental');
        if (txtMotivo) {
            txtMotivo.value = '';
            txtMotivo.readOnly = false;
            txtMotivo.removeAttribute('aria-invalid');
        }

        const errEl = document.getElementById('excepcion-motivo-error');
        if (errEl) errEl.remove();

        const btnConfirmar = $('#btn-confirmar-excepcion');
        if (btnConfirmar) btnConfirmar.classList.remove('hidden');

        const btnCancelar = $('#btn-cancelar-excepcion');
        if (btnCancelar) btnCancelar.classList.remove('hidden');

        hide($('#panel-excepcion-crediticia'));
        hide($('#panel-excepcion-inactiva'));
        hide($('#panel-excepcion-activa'));
        hide($('#excepcion-alcance-nota'));

        // VENTA-CREDITO-ARQUITECTURA-VISUAL-01: cualquier reset vuelve el panel al modo
        // "formulario" (nunca debe quedar el resumen colapsado mostrado sin una excepción
        // realmente confirmada).
        show($('#excepcion-formulario'));
        hide($('#excepcion-confirmada-resumen'));

        // CREDITO-VISUAL-03: aria-expanded sincronizado con el mismo estado que gobierna
        // mostrar/ocultar el panel — nunca queda un valor stale en el disparador.
        const btnAplicarExcepcionReset = $('#btn-aplicar-excepcion');
        if (btnAplicarExcepcionReset) btnAplicarExcepcionReset.setAttribute('aria-expanded', 'false');
    }

    // Humanización SOLO de presentación (mismo criterio que Cliente/Details_tw.cshtml): el backend
    // arma los textos con el nombre técnico del enum TipoDocumentoCliente y ese texto también se
    // persiste/audita tal cual, así que se traduce acá únicamente para mostrar.
    function humanizarDocumentos(texto) {
        return String(texto ?? '')
            .replace(/ReciboSueldo/g, 'Recibo de sueldo')
            .replace(/ConstanciaCUIL/g, 'Constancia CUIL');
    }

    // Tras aplicar la excepción documental el resultado no puede seguir diciendo «No viable». La excepción sólo cubre
    // documentación (categoría 1): si no queda otro motivo bloqueante, el resultado pasa a
    // «Viable con excepción»; se guarda el estado original para restaurarlo al retirarla.
    function reflejarExcepcionEnEstado() {
        const estadoEl = $('#verificacion-estado');
        if (!estadoEl || estadoEl.dataset.textoOriginal !== undefined) return;
        const quedanBloqueantes = (ultimaPrevalidacion?.motivos || [])
            .some(m => m.esBloqueante && m.categoria !== 1);
        if (quedanBloqueantes) return;
        estadoEl.dataset.textoOriginal = estadoEl.textContent;
        estadoEl.dataset.claseOriginal = estadoEl.className;
        estadoEl.textContent = 'Viable con excepción';
        estadoEl.className = 'badge-erp badge-erp-warning';
    }

    function restaurarEstadoSinExcepcion() {
        const estadoEl = $('#verificacion-estado');
        if (!estadoEl || estadoEl.dataset.textoOriginal === undefined) return;
        estadoEl.textContent = estadoEl.dataset.textoOriginal;
        estadoEl.className = estadoEl.dataset.claseOriginal;
        delete estadoEl.dataset.textoOriginal;
        delete estadoEl.dataset.claseOriginal;
    }

    function mostrarResultadoVerificacion(data) {
        const panelResultado = $('#panel-resultado-verificacion');
        const estado = $('#verificacion-estado');
        const resultados = {
            success: { clase: 'badge-erp-success', texto: 'Aprobado' },
            warning: { clase: 'badge-erp-warning', texto: 'Requiere autorización' },
            danger:  { clase: 'badge-erp-danger',  texto: 'No viable' }
        };
        const resultado = resultados[data.colorBadge] || resultados.danger;
        delete estado.dataset.textoOriginal;
        delete estado.dataset.claseOriginal;
        estado.textContent = resultado.texto;
        estado.className = `badge-erp ${resultado.clase}`;

        $('#verificacion-limite').textContent = formatCurrency(data.limiteCredito || 0);
        $('#verificacion-utilizado').textContent = formatCurrency(data.creditoUtilizado || 0);
        $('#verificacion-saldo').textContent = formatCurrency(data.cupoDisponible || 0);
        const total = parseFloat(hdnTotal?.value) || 0;

        document.dispatchEvent(new CustomEvent('venta:credito-validado', {
            detail: { aprobado: data.resultado === RESULTADO_PREVAL.Aprobable }
        }));

        const panelInsuficiente = $('#panel-cupo-insuficiente');
        hide(panelInsuficiente);

        if (total > 0 && data.cupoDisponible !== undefined && data.cupoDisponible < total) {
            const faltante = total - data.cupoDisponible;
            $('#cupo-insuficiente-detalle').textContent =
                `La venta es de ${formatCurrency(total)}. Faltan ${formatCurrency(faltante)}.`;
            show(panelInsuficiente);
        }

        show(panelResultado);

        creditoCupoDisponible = data.cupoDisponible ?? null;
    }

    function mostrarMotivos(data) {
        const panel = $('#panel-motivos');
        const lista = $('#lista-motivos');
        lista.innerHTML = '';

        // Documentación (1), Cupo (2) y Mora (3) tienen su propio aviso: el motivo se repite acá solo si ese aviso no está a la
        // vista (la excepción documental oculta el de documentación). El cupo siempre se ve en la lista de arriba. Las demás
        // categorías no tienen aviso propio y siempre se muestran.
        const autoridadDedicadaVisible = {
            1: !$('#panel-documentacion-faltante')?.classList.contains('hidden'),
            2: true,
            3: !$('#panel-alerta-mora')?.classList.contains('hidden')
        };
        const motivosOriginales = data.motivos || [];
        const motivos = motivosOriginales.filter(m => !autoridadDedicadaVisible[m.categoria]);

        if (motivos.length > 0) {
            motivos.forEach(m => {
                // Con la excepción aplicada, la documentación deja de ser un pendiente: se informa como resuelta.
                const esDocumentacionExceptuada = m.categoria === 1 && excepcionActiva;
                const div = document.createElement('div');
                div.className = 'venta-credito__aviso';
                div.dataset.bloqueante = String(!esDocumentacionExceptuada && m.esBloqueante === true);
                // El servidor ya calculó el valor y su unidad (nunca se recalcula acá, ver
                // wwwroot/js/CLAUDE.md); sólo se elige qué campo mostrar, monto o días.
                const valorTexto = (m.montoAsociado != null)
                    ? formatCurrency(m.montoAsociado)
                    : (m.diasAsociado != null ? `${m.diasAsociado} día${m.diasAsociado === 1 ? '' : 's'}` : null);
                const titulo = esDocumentacionExceptuada ? 'Documentación: se sigue con excepción' : esc(humanizarDocumentos(m.titulo));
                // D-02: categoría 7 = Referencias. La decisión es del servidor; acá sólo se muestra el motivo y el enlace
                // (relativo, generado por el servidor) a la sección de referencias del cliente.
                const enlaceReferencias = (m.categoria === 7 && typeof m.urlAccion === 'string' && m.urlAccion.startsWith('/'))
                    ? ` <a href="${encodeURI(m.urlAccion)}" class="erp-enlace" data-venta-referencias-enlace>Ver referencias del cliente</a>`
                    : '';
                const descripcion = (esDocumentacionExceptuada
                    ? ''
                    : esc(humanizarDocumentos(m.descripcion))) + (m.categoria === 7 ? '. Otra persona va a tener que autorizar la venta.' : '');
                div.innerHTML = `
                    <p class="venta-credito__titulo">${titulo}${(valorTexto && !esDocumentacionExceptuada) ? `: ${valorTexto}` : ''}</p>
                    ${descripcion || enlaceReferencias ? `<p>${descripcion}${enlaceReferencias}</p>` : ''}`;
                lista.appendChild(div);
            });
            show(panel);
        } else if (motivosOriginales.length === 0 && data.mensajeResumen && data.colorBadge !== 'success') {
            // Sin motivos granulares desde el origen (no por el filtrado de arriba): conservar
            // el resumen genérico del servidor como única explicación disponible. Aprobado no lo
            // necesita: repite el resultado y el cupo que ya se ven arriba.
            const resumen = document.createElement('p');
            resumen.textContent = data.mensajeResumen;
            lista.appendChild(resumen);
            show(panel);
        } else {
            // Todos los motivos quedaron cubiertos por un panel dedicado visible (o no había
            // ninguno).
            hide(panel);
        }
    }

    function mostrarAlertaMora(data) {
        const panel = $('#panel-alerta-mora');
        if (data.tieneMora) {
            const textos = [];
            if (data.diasMora) textos.push(`${data.diasMora} ${data.diasMora === 1 ? 'día' : 'días'} de atraso`);
            if (data.montoMora) textos.push(`debe ${formatCurrency(data.montoMora)}`);
            $('#alerta-mora-texto').textContent = textos.join(', ');

            // Sin un motivo de categoría Mora (3), el atraso está por debajo de todo umbral de autorización o bloqueo.
            const motivoMora = (data.motivos || []).find((m) => m.categoria === 3);
            panel.dataset.bloqueante = String(motivoMora?.esBloqueante === true);
            show(panel);
        } else {
            hide(panel);
        }
    }

    function mostrarDocumentacionFaltante(data) {
        const panel = $('#panel-documentacion-faltante');
        if (data.documentacionCompleta) {
            hide(panel);
            return;
        }

        const lista = $('#lista-docs-faltantes');
        lista.innerHTML = '';

        const agregarDoc = (nombre, tipo) => {
            const item = document.createElement('li');
            item.textContent = humanizarDocumentos(nombre) + (tipo === 'vencido' ? ' (vencido)' : '');
            lista.appendChild(item);
        };

        (data.documentosFaltantes || []).forEach(d => agregarDoc(d, 'faltante'));
        (data.documentosVencidos || []).forEach(d => agregarDoc(d, 'vencido'));

        if (lista.childElementCount > 0) {
            show(panel);
        } else {
            const item = document.createElement('li');
            item.textContent = 'El legajo del cliente está incompleto.';
            lista.appendChild(item);
            show(panel);
        }
    }

    // La verificación de elegibilidad se dispara sola (sin botón) cuando el
    // tipo de pago es crédito/cta. cte. y ya hay cliente + total > 0. Memoiza
    // por clienteId+total para no repetir el fetch si nada relevante cambió.
    function mostrarEstadoVerificandoCrediticia(verificando) {
        const texto = $('#verificacion-crediticia-auto-texto');
        if (texto) texto.textContent = verificando ? 'Revisando el crédito del cliente…' : '';
    }

    async function verificarElegibilidadAuto({ forzar = false } = {}) {
        if (!esTipoPagoCredito(selectTipoPago?.value)) return;

        const clienteId = parseInt(hdnClienteId?.value);
        const total = parseFloat(hdnTotal?.value) || 0;
        if (!clienteId || total <= 0) {
            const texto = $('#verificacion-crediticia-auto-texto');
            if (texto) texto.textContent = 'Falta el cliente o los productos para revisar el crédito.';
            return;
        }

        const clave = `${clienteId}:${total.toFixed(2)}`;
        if (!forzar && clave === verificacionAutoKey) return;

        // BUG reportado: re-verificar (p.ej. reclick en "Verificar crédito") borraba
        // siempre la excepción recién confirmada por el operador, obligándolo a
        // rehacerla en bucle. Si ya hay una excepción confirmada para este mismo
        // cliente+monto (nada relevante cambió), se preserva; sólo se descarta si
        // cambia el cliente o el total, porque ahí sí corresponde una evaluación nueva.
        //
        // BUG reportado (recarga de página): además del reclick con la misma clave,
        // la primerísima verificación automática al cargar la página (verificacionAutoKey
        // todavía null en ese momento) debe preservar una excepción ya hidratada desde
        // el servidor (ver bloque de hidratación en Init, más abajo) — si no, este reset
        // la pisaba antes de que el operador llegara a ver nada, y el guard de submit
        // volvía a exigir repetirla aunque ya estuviera auditada.
        const primeraVerificacionAuto = verificacionAutoKey === null;
        const preservarExcepcion = excepcionActiva && (clave === verificacionAutoKey || primeraVerificacionAuto);
        clearFeedback();
        resetVerificacion();
        if (!preservarExcepcion) {
            resetExcepcionCrediticia();
        }
        mostrarEstadoVerificandoCrediticia(true);

        try {
            // En edición, el crédito propio de la venta no cuenta como cupo ya usado (ver ValidacionVentaService).
            const ventaIdEdicion = window.ventaInicial?.id ? `&ventaId=${encodeURIComponent(window.ventaInicial.id)}` : '';
            const data = await fetchJson(`/api/ventas/PrevalidarCredito?clienteId=${clienteId}&monto=${total}${ventaIdEdicion}`);
            verificacionAutoKey = clave;
            ultimaPrevalidacion = data;

            mostrarResultadoVerificacion(data);
            mostrarAlertaMora(data);

            if (preservarExcepcion) {
                // La excepción activa ya oculta estos paneles (ver mostrarPanelExcepcion);
                // no deben reaparecer detrás de una re-verificación forzada.
                hide($('#panel-documentacion-faltante'));
                hide($('#panel-cupo-insuficiente'));
                // mostrarResultadoVerificacion repintó el pill con el resultado crudo
                // («No viable»); con la excepción preservada debe seguir en «Viable con excepción».
                reflejarExcepcionEnEstado();
            } else {
                mostrarDocumentacionFaltante(data);
                actualizarDisponibilidadExcepcion(data);
            }

            // CREDITO-VISUAL-02A: mostrarMotivos() decide qué categorías duplicar según qué
            // paneles dedicados (Cupo/Documentación/Mora) quedaron visibles arriba en este
            // mismo ciclo; por eso corre al final, después de que su estado ya es definitivo.
            mostrarMotivos(data);

            // H5 (alcance): actualizar la nota de "persisten otras condiciones" con cada
            // verificación fresca, tanto si el panel de excepción está recién abierto como si
            // ya viene confirmado desde la hidratación (preservarExcepcion). Va después de
            // actualizarDisponibilidadExcepcion(): ésta pasa por resetExcepcionCrediticia(), que
            // oculta la nota junto con el resto del panel — si se pintara antes, quedaría pisada.
            const notaAlcance = $('#excepcion-alcance-nota');
            if (notaAlcance) notaAlcance.classList.toggle('hidden', !tieneOtrasCondicionesPendientes(data));

        } catch (err) {
            console.error('[venta-credito] No se pudo revisar el crédito.', err);
            showFeedback('No se pudo revisar el crédito del cliente. Recargá la página para probar de nuevo.', 'error');
        } finally {
            mostrarEstadoVerificandoCrediticia(false);
        }
    }

    document.addEventListener('venta:solicitar-verificacion-credito', () => {
        verificarElegibilidadAuto({ forzar: true });
    });

    // ── 10. Exception Workflow ────────────────────────────────────────
    // excepcionActiva = true means the panel is open AND the user confirmed with motivo.
    // The hidden field is only set to 'true' at submit time, never at panel-open time.

    function mostrarPanelExcepcion() {
        if (!esPrevalidacionExceptuable(ultimaPrevalidacion)) {
            resetExcepcionCrediticia();
            showFeedback('Primero hay que revisar el crédito del cliente.', 'warning');
            return;
        }

        const btnAplicarExcepcion = $('#btn-aplicar-excepcion');
        if (btnAplicarExcepcion) btnAplicarExcepcion.setAttribute('aria-expanded', 'true');

        hide($('#panel-excepcion-inactiva'));
        show($('#panel-excepcion-activa'));
        hide($('#panel-cupo-insuficiente'));
        hide($('#panel-documentacion-faltante'));
        // CREDITO-VISUAL-02A: al ocultar los paneles dedicados de Cupo/Documentación, dejan de
        // ser autoridad visible — los motivos deben reaparecer con esos hechos para no perder
        // información (caso obligatorio "excepción aplicada").
        mostrarMotivos(ultimaPrevalidacion);
        const txt = $('#txt-excepcion-documental');
        if (txt) txt.focus();
    }

    function ocultarPanelExcepcion() {
        excepcionActiva = false;
        restaurarEstadoSinExcepcion();
        const hdnExcepcion = $('#hdn-aplicar-excepcion');
        if (hdnExcepcion) hdnExcepcion.value = 'false';

        const txtMotivo = $('#txt-excepcion-documental');
        if (txtMotivo) {
            txtMotivo.value = '';
            txtMotivo.readOnly = false;
            txtMotivo.removeAttribute('aria-invalid');
        }
        // Clear any inline error
        const errEl = document.getElementById('excepcion-motivo-error');
        if (errEl) errEl.remove();

        // Restore buttons
        const btnConfirmar = $('#btn-confirmar-excepcion');
        if (btnConfirmar) btnConfirmar.classList.remove('hidden');
        const btnCancelar = $('#btn-cancelar-excepcion');
        if (btnCancelar) btnCancelar.classList.remove('hidden');

        const btnAplicarExcepcion = $('#btn-aplicar-excepcion');
        if (btnAplicarExcepcion) btnAplicarExcepcion.setAttribute('aria-expanded', 'false');

        // VENTA-CREDITO-ARQUITECTURA-VISUAL-01: cancelar vuelve siempre al formulario
        // (el resumen colapsado sólo tiene sentido con una excepción ya confirmada).
        show($('#excepcion-formulario'));
        hide($('#excepcion-confirmada-resumen'));

        if (esPrevalidacionExceptuable(ultimaPrevalidacion)) {
            show($('#panel-excepcion-crediticia'));
            show($('#panel-excepcion-inactiva'));
            // CREDITO-VISUAL-03: al cancelar, el foco vuelve al disparador — sólo cuando
            // sigue visible/focusable (mismo estándar que "foco vuelve al disparador al
            // cerrar" ya usado en los modales, ver ERP-UI-STANDARD.md).
            btnAplicarExcepcion?.focus();
        } else {
            hide($('#panel-excepcion-crediticia'));
            hide($('#panel-excepcion-inactiva'));
        }
        hide($('#panel-excepcion-activa'));

        if (ultimaPrevalidacion) {
            mostrarResultadoVerificacion(ultimaPrevalidacion);
            mostrarDocumentacionFaltante(ultimaPrevalidacion);
            // CREDITO-VISUAL-02A: los paneles dedicados de Cupo/Documentación recién volvieron a
            // ser autoridad visible arriba — recalcular qué categorías siguen necesitando Otros
            // motivos (deja de duplicar lo que esos paneles ya vuelven a cubrir).
            mostrarMotivos(ultimaPrevalidacion);
        }
    }

    $('#btn-aplicar-excepcion')?.addEventListener('click', mostrarPanelExcepcion);
    $('#btn-cancelar-excepcion')?.addEventListener('click', () => {
        ocultarPanelExcepcion();
        window.VentaWizard?.avisar?.('');
    });

    // Deja el panel de excepción en el estado "confirmada": textarea bloqueado con el
    // motivo, botones ocultos y badge de aplicada. La usan tanto la confirmación manual
    // («Aplicar la excepción») como la hidratación al cargar la página cuando el
    // servidor ya tiene una excepción documental auditada para esta venta (ver Init).
    function activarExcepcionConfirmada(motivo) {
        const conFoco = $('#excepcion-formulario')?.contains(document.activeElement);
        excepcionActiva = true;
        const hdnExcepcion = $('#hdn-aplicar-excepcion');
        if (hdnExcepcion) hdnExcepcion.value = 'true';

        show($('#panel-excepcion-crediticia'));
        // CREDITO-VISUAL-03: #btn-aplicar-excepcion (el disparador con aria-controls/
        // aria-expanded) queda oculto en este estado confirmado — no forzamos aria-expanded
        // acá porque no hay control accesible visible que deba reflejar apertura (ver
        // resetExcepcionCrediticia/mostrarPanelExcepcion/ocultarPanelExcepcion, que sí lo
        // sincronizan mientras el disparador está visible).
        hide($('#panel-excepcion-inactiva'));
        show($('#panel-excepcion-activa'));

        const txtMotivo = $('#txt-excepcion-documental');
        if (txtMotivo) {
            txtMotivo.value = motivo;
            txtMotivo.readOnly = true;
        }
        const btnConfirmar = $('#btn-confirmar-excepcion');
        if (btnConfirmar) btnConfirmar.classList.add('hidden');
        const btnCancelar = $('#btn-cancelar-excepcion');
        if (btnCancelar) btnCancelar.classList.add('hidden');

        // VENTA-CREDITO-ARQUITECTURA-VISUAL-01: ya confirmada, el formulario completo
        // (textarea de ~80px siempre visible) deja paso al teaser colapsado — mismo
        // motivo, sin textarea permanente en pantalla. El textarea sigue existiendo
        // (oculto) porque su valor es el que viaja en el submit.
        hide($('#excepcion-formulario'));
        show($('#excepcion-confirmada-resumen'));
        // El botón pulsado desaparece: el foco pasa a la confirmación (al cargar la página no se mueve).
        if (conFoco) $('#excepcion-confirmada-resumen')?.focus();
        const resumenMotivo = $('#excepcion-motivo-resumen');
        if (resumenMotivo) resumenMotivo.textContent = motivo;

        // VENTA-CREDITO-ARQUITECTURA-VISUAL-02 (§11/§12): "Otros motivos" se renderizó la
        // última vez en mostrarPanelExcepcion(), con excepcionActiva todavía en false (recién
        // se pone true un par de líneas arriba) — sin este refresco, la categoría 1 quedaba
        // con el rojo de bloqueante real un ciclo entero después de confirmar la excepción.
        if (ultimaPrevalidacion) mostrarMotivos(ultimaPrevalidacion);
        reflejarExcepcionEnEstado();
    }

    function marcarMotivoExcepcion(mensaje) {
        const txtMotivo = $('#txt-excepcion-documental');
        if (!txtMotivo) return;
        let errEl = document.getElementById('excepcion-motivo-error');
        if (!errEl) {
            errEl = document.createElement('p');
            errEl.id = 'excepcion-motivo-error';
            errEl.className = 'erp-campo__error';
            txtMotivo.insertAdjacentElement('afterend', errEl);
        }
        errEl.textContent = mensaje;
        txtMotivo.setAttribute('aria-invalid', 'true');
        txtMotivo.setAttribute('aria-describedby', errEl.id);
        txtMotivo.focus();
    }

    // «Aplicar la excepción»: valida motivo, activa la excepción y bloquea el panel para edición
    $('#btn-confirmar-excepcion')?.addEventListener('click', function () {
        const txtMotivo = $('#txt-excepcion-documental');
        const motivo = txtMotivo ? txtMotivo.value.trim() : '';

        if (!motivo) {
            marcarMotivoExcepcion('Escribí el motivo para seguir sin la documentación.');
            return;
        }

        // Motivo válido: la excepción viaja en el submit MVC canónico. No confirma
        // ni factura desde el navegador.
        activarExcepcionConfirmada(motivo);
        window.VentaWizard?.avisar?.('');

        document.dispatchEvent(new CustomEvent('venta:credito-validado', {
            detail: { aprobado: true, configurado: false }
        }));
    });

    function actualizarCantidadDetalle(index, value) {
        const detalle = detalles[index];
        if (!detalle) return;
        const input = tbodyDetalles?.querySelector(`[data-quantity-input][data-index="${index}"]`);
        const error = tbodyDetalles?.querySelector(`#detalle-cantidad-error-${index}`);
        const cantidad = Number(value);
        let mensaje = '';

        if (!Number.isInteger(cantidad) || cantidad < 1) mensaje = 'Ingresá una cantidad entera mayor que cero.';
        else if (detalle.productoUnidadId && cantidad !== 1) mensaje = 'Cada unidad se vende de a una.';
        else if (!puedeDescuentos && detalle.lineaId && cantidad > (detalle.cantidadInicial || 0)) {
            // El navegador no conoce los descuentos (no se los envía): por seguridad una línea ya guardada
            // no puede crecer sin ventas.discount; las unidades extra se agregan como línea nueva.
            mensaje = 'Para sumar más, agregá el producto otra vez.';
        } else {
            const maximoCantidad = obtenerMaximoCantidadEditable(detalle);
            if (maximoCantidad !== null && cantidad > maximoCantidad) {
                mensaje = detalle.cantidadInicial > 0 && detalle.stock === 0
                    ? 'No hay más stock. Podés dejar esta cantidad o bajarla.'
                    : `No alcanza el stock: hay ${maximoCantidad}.`;
            }
        }

        if (mensaje) {
            if (input) input.value = String(detalle.cantidad);
            if (error) error.textContent = mensaje;
            input?.setAttribute('aria-invalid', 'true');
            return;
        }

        detalle.cantidad = cantidad;
        detalle.subtotal = calcularSubtotalLinea(detalle.precioUnitario, cantidad, detalle.descuento);
        if (input) {
            input.value = String(cantidad);
            input.setAttribute('aria-invalid', 'false');
        }
        if (error) error.textContent = '';
        const subtotal = tbodyDetalles?.querySelector(`[data-line-subtotal="${index}"]`);
        if (subtotal) subtotal.textContent = formatCurrency(detalle.subtotal);
        const armadoElegido = armadosDisponibles.find(a => String(a.tipo) === valorArmadoSeleccionado(detalle));
        const armadoCosto = tbodyDetalles?.querySelector(`[data-armado-costo="${index}"]`);
        if (armadoCosto && armadoElegido) {
            armadoCosto.textContent = armadoElegido.precio > 0 ? `${cantidad} × ${formatCurrency(armadoElegido.precio)} = ${formatCurrency(armadoElegido.precio * cantidad)}` : 'Sin costo';
        }
        const cantidadOculta = detallesHiddenInputs?.querySelector(`[name="Detalles[${index}].Cantidad"]`);
        const subtotalOculto = detallesHiddenInputs?.querySelector(`[name="Detalles[${index}].Subtotal"]`);
        if (cantidadOculta) cantidadOculta.value = String(cantidad);
        if (subtotalOculto) subtotalOculto.value = String(detalle.subtotal);
        invalidarVerificacionCrediticia();
        recalcularTotales();
    }

    tbodyDetalles?.addEventListener('change', function (e) {
        const armado = e.target.closest('[data-armado-select]');
        if (armado) {
            aplicarArmadoLinea(parseInt(armado.dataset.armadoSelect, 10), armado.value);
            return;
        }

        const input = e.target.closest('[data-quantity-input]');
        if (!input) return;
        actualizarCantidadDetalle(parseInt(input.dataset.index, 10), input.value);
    });

    // Enter confirma lo escrito en el lugar: la cantidad de una línea o el producto por agregar. No avanza de paso.
    tbodyDetalles?.addEventListener('keydown', function (e) {
        const input = e.key === 'Enter' && e.target.closest('[data-quantity-input]');
        if (input) actualizarCantidadDetalle(parseInt(input.dataset.index, 10), input.value);
    });
    [txtCantidad, txtDescuentoItem].forEach((campo) => campo?.addEventListener('keydown', (e) => {
        if (e.key === 'Enter') btnAgregarProducto?.click();
    }));

    // Clear inline error when typing in motivo
    $('#txt-excepcion-documental')?.addEventListener('input', function () {
        this.removeAttribute('aria-invalid');
        this.removeAttribute('aria-describedby');
        document.getElementById('excepcion-motivo-error')?.remove();
    });

    const ventaForm = document.getElementById('venta-form');

    if (ventaForm) {
        ventaForm.addEventListener('submit', async function (e) {
            if (submitFinalEnCurso) {
                e.preventDefault();
                return;
            }

            // venta-page-wizard.js corre antes y ya pudo frenar el envío para mostrar lo que falta. preventDefault() no detiene a
            // los demás listeners: sin esta salida, los botones quedarían deshabilitados sin que se envíe nada.
            if (e.defaultPrevented) return;
            const boton = e.submitter;

            const trazableSinUnidad = detalles.find(d => d.requiereNumeroSerie && !d.productoUnidadId);
            if (trazableSinUnidad) {
                e.preventDefault();
                window.VentaWizard?.setActiveStep?.('productos');
                showFeedback(`Falta elegir la unidad de ${trazableSinUnidad.nombre}.`, 'error');
                tbodyDetalles?.querySelector(`[data-asignar-unidad="${detalles.indexOf(trazableSinUnidad)}"]`)?.focus();
                return;
            }

            const unidadCantidadInvalida = detalles.find(d => d.productoUnidadId && d.cantidad !== 1);
            if (unidadCantidadInvalida) {
                e.preventDefault();
                window.VentaWizard?.setActiveStep?.('productos');
                showFeedback('Cada unidad se vende de a una: la cantidad tiene que ser 1.', 'error');
                return;
            }

            const unidadesDuplicadas = detalles
                .filter(d => d.productoUnidadId != null)
                .map(d => Number(d.productoUnidadId))
                .filter((id, index, arr) => arr.indexOf(id) !== index);
            if (unidadesDuplicadas.length > 0) {
                e.preventDefault();
                window.VentaWizard?.setActiveStep?.('productos');
                showFeedback('La misma unidad está en dos líneas. Cambiá una.', 'error');
                return;
            }

            if (!reintentandoSubmitConDatosTarjeta &&
                esTipoPagoTarjeta(selectTipoPago?.value) &&
                parseInt(selectTarjeta?.value) &&
                (!hdnTarjetaNombre?.value || !hdnTarjetaTipo?.value)) {
                e.preventDefault();
                await cargarTarjetasActivas();
                const info = poblarDatosTarjetaSeleccionada();

                if (!info) {
                    window.VentaWizard?.setActiveStep?.('pago');
                    showFeedback('No se pudieron traer los datos de la tarjeta. Elegila de nuevo.', 'error');
                    return;
                }

                reintentandoSubmitConDatosTarjeta = true;
                // Con el mismo botón: su accionConfirmacion decide si se confirma o solo se guarda.
                ventaForm.requestSubmit(boton);
                return;
            }

            reintentandoSubmitConDatosTarjeta = false;

            // Crédito/cta. cte. con resultado NoViable y sin excepción confirmada: no dejar
            // pasar el envío a ciegas. Se lo lleva a Forma de pago para que vea el motivo y pueda aplicar la excepción.
            if (esTipoPagoCredito(selectTipoPago?.value) &&
                ultimaPrevalidacion?.resultado === RESULTADO_PREVAL.NoViable &&
                !excepcionActiva) {
                e.preventDefault();
                window.VentaWizard?.setActiveStep?.('credito');
                showFeedback('El cliente no cumple los requisitos para este crédito. Mirá qué falta.', 'warning');
                return;
            }

            const panelActivo = $('#panel-excepcion-activa');
            const panelVisible = panelActivo && !panelActivo.classList.contains('hidden');

            // Panel de excepción abierto sin confirmar: bloquear y pedir el motivo.
            if (panelVisible) {
                const hdnExcepcion = $('#hdn-aplicar-excepcion');
                if (!hdnExcepcion || hdnExcepcion.value !== 'true') {
                    e.preventDefault();
                    window.VentaWizard?.setActiveStep?.('credito');
                    marcarMotivoExcepcion('Tocá «Aplicar la excepción» o «No aplicarla».');
                    return;
                }
            }

            // Todas las guardas pasaron: Create y Edit continúan por sus actions
            // MVC canónicas. El controlador decide la redirección a crédito luego de
            // persistir, por lo que no se crean borradores desde el navegador.
            submitFinalEnCurso = true;
            boton?.setAttribute('aria-busy', 'true');
            // El botón pulsado queda habilitado a propósito: deshabilitado, su accionConfirmacion no viaja con el formulario.
            ventaForm.querySelectorAll('button[type="submit"]').forEach(btn => {
                if (btn !== boton) btn.disabled = true;
            });
        });
    }

    // Volver con "atrás" puede restaurar la página desde bfcache con el botón aún en curso.
    window.addEventListener('pageshow', (evento) => {
        if (!evento.persisted) return;
        submitFinalEnCurso = false;
        ventaForm?.querySelectorAll('button[type="submit"]').forEach((btn) => {
            btn.disabled = false;
            btn.removeAttribute('aria-busy');
        });
    });

    // ── 11. Documentación del crédito (<dialog> nativo; lo abre y lo cierra shared-ui.js) ──
    function prepararDocumentacion() {
        const clienteId = parseInt(hdnClienteId?.value);
        const listaModal = $('#modal-lista-docs');
        if (!clienteId || !listaModal) return;

        const pendientes = [
            ...(ultimaPrevalidacion?.documentosFaltantes || []).map(d => `Falta: ${humanizarDocumentos(d)}`),
            ...(ultimaPrevalidacion?.documentosVencidos || []).map(d => `Vencido: ${humanizarDocumentos(d)}`)
        ];
        const lista = document.createElement('ul');
        pendientes.forEach(texto => {
            const item = document.createElement('li');
            item.textContent = texto;
            lista.appendChild(item);
        });
        listaModal.replaceChildren(...(pendientes.length > 0 ? [lista] : []));

        const selectTipo = $('#select-tipo-documento');
        selectTipo.replaceChildren(new Option('Elegí el documento', ''), ...TIPO_DOC_CLIENTE.map(([valor, nombre]) => new Option(nombre, valor)));

        if (btnIrDocumentacion) btnIrDocumentacion.dataset.href = `/DocumentoCliente/Upload?clienteId=${clienteId}`;

        const inputFile = $('#input-doc-archivo');
        if (inputFile) inputFile.value = '';
        hide($('#doc-upload-feedback'));
        $('#btn-subir-documento').disabled = true;
    }

    $('#btn-cargar-documentacion')?.addEventListener('click', prepararDocumentacion);

    // File selection
    $('#input-doc-archivo')?.addEventListener('change', function () {
        // Enable upload button when file + type selected
        const tipoDoc = $('#select-tipo-documento')?.value;
        $('#btn-subir-documento').disabled = !(this.files.length > 0 && tipoDoc);
    });

    $('#select-tipo-documento')?.addEventListener('change', function () {
        const file = $('#input-doc-archivo')?.files?.length > 0;
        $('#btn-subir-documento').disabled = !(file && this.value);
    });

    // Upload document via AJAX
    $('#btn-subir-documento')?.addEventListener('click', async function () {
        const clienteId = parseInt(hdnClienteId?.value);
        const file = $('#input-doc-archivo')?.files?.[0];
        const tipoDoc = $('#select-tipo-documento')?.value;
        const feedback = $('#doc-upload-feedback');

        if (!clienteId || !file || !tipoDoc) {
            feedback.className = 'alert-erp alert-erp-error';
            feedback.textContent = !file ? 'Elegí el archivo.' : 'Elegí qué documento es.';
            show(feedback);
            return;
        }

        this.disabled = true;
        this.textContent = 'Subiendo…';

        try {
            const formData = new FormData();
            formData.append('ClienteId', clienteId);
            formData.append('TipoDocumento', tipoDoc);
            formData.append('Archivo', file);

            const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
            const resp = await fetch('/DocumentoCliente/Upload', {
                method: 'POST',
                headers: {
                    ...(token ? { 'RequestVerificationToken': token } : {}),
                    'X-Requested-With': 'XMLHttpRequest',
                    'Accept': 'application/json'
                },
                body: formData
            });

            const contentType = resp.headers.get('content-type') || '';
            const payload = contentType.includes('application/json')
                ? await resp.json()
                : null;

            if (resp.ok && (!payload || payload.success !== false)) {
                feedback.className = 'alert-erp alert-erp-success';
                feedback.textContent = payload?.message || 'Documento subido.';
                show(feedback);
                // Reset file input
                $('#input-doc-archivo').value = '';
                // Con el documento cargado el resultado puede cambiar: se vuelve a revisar el crédito.
                verificarElegibilidadAuto({ forzar: true });
            } else {
                feedback.className = 'alert-erp alert-erp-error';
                feedback.textContent = payload?.message || 'No se pudo subir el documento. Probá de nuevo.';
                show(feedback);
            }
        } catch {
            feedback.className = 'alert-erp alert-erp-error';
            feedback.textContent = 'No se pudo subir el documento: falló la conexión.';
            show(feedback);
        } finally {
            this.disabled = false;
            this.textContent = 'Subir';
        }
    });

    // El importe del cheque tiene que ser el total a cobrar: se puede poner con un clic. Lo valida el servidor.
    document.querySelector('[data-cheque-usar-total]')?.addEventListener('click', () => {
        const monto = $('#txt-monto-cheque');
        const total = parseFloat(totalFinal?.dataset.valor) || 0;
        if (!monto || total <= 0) return;
        monto.value = total.toFixed(2);
        monto.dispatchEvent(new Event('input', { bubbles: true }));
        monto.focus();
    });

    // ── Init ──────────────────────────────────────────────────────────

    // Seed del cliente existente en modo edición: hidrata el display a partir
    // del modelo (la venta ya tiene ClienteId) para que no aparezca "Sin
    // seleccionar" al editar/convertir una operación con cliente asignado.
    if (window.ventaInicial && window.ventaInicial.cliente && window.ventaInicial.cliente.id) {
        const ci = window.ventaInicial.cliente;
        clienteSeleccionado = {
            id: String(ci.id),
            nombre: ci.nombre || '',
            apellido: '',
            tipoDocumento: '',
            numeroDocumento: ci.documento || '',
            display: ci.nombre || '',
            documentoTexto: ci.documento || ''
        };
        if (hdnClienteId) hdnClienteId.value = clienteSeleccionado.id;
        cargarNotasCreditoCliente();
        if (infoClienteNombre) infoClienteNombre.textContent = clienteSeleccionado.display;
        if (infoClienteDoc) infoClienteDoc.textContent = clienteSeleccionado.documentoTexto && `Documento: ${clienteSeleccionado.documentoTexto}`;
        show(infoCliente);
        if (inputBuscarCliente) hide(inputBuscarCliente.parentElement);
        verificarActualizacionCliente();
    }

    // Seed de detalles existentes en modo edición (Fase 8.2.S)
    if (window.ventaInicial && Array.isArray(window.ventaInicial.detalles)) {
        window.ventaInicial.detalles.forEach(function (d) {
            detalles.push({
                lineaId: d.lineaId || null,
                productoId: d.productoId,
                codigo: d.codigo || '',
                nombre: d.nombre || '',
                cantidad: d.cantidad || 1,
                precioUnitario: parseFloat(d.precioUnitario) || 0,
                descuento: parseFloat(d.descuento) || 0,
                subtotal: parseFloat(d.subtotal) || 0,
                stock: d.stock ?? 0,
                stockConocido: d.stock !== null && d.stock !== undefined,
                cantidadInicial: d.cantidad || 1,
                requiereNumeroSerie: !!d.requiereNumeroSerie,
                productoUnidadId: d.productoUnidadId || null,
                productoUnidadLabel: d.productoUnidadLabel || (d.productoUnidadId ? String(d.productoUnidadId) : ''),
                tipoArmado: d.tipoArmado ?? null,
                entregaCajaCerrada: !!d.entregaCajaCerrada,
                enviarADomicilio: d.enviarADomicilio !== false
            });
        });
    }

    // Hidratar excepción documental ya autorizada en el servidor (Model.TieneExcepcionDocumentalRegistrada,
    // parseada de MotivoAutorizacion "EXCEPCION_DOC|..."). Sin esto, `excepcionActiva` arrancaba
    // siempre en false en cada recarga de la página y el guard de submit de más abajo volvía a
    // exigir repetir una excepción que el propio servidor ya tenía auditada, bloqueando "Confirmar
    // operación" sin enviar ningún POST. Debe correr antes de las llamadas de abajo (disparan la
    // primera verificación automática) para que preservarExcepcion la respete desde el arranque.
    if (ventaForm?.dataset.excepcionDocumentalRegistrada === 'true') {
        activarExcepcionConfirmada(ventaForm.dataset.excepcionDocumentalMotivo || '(motivo registrado previamente)');
    }

    // Envío y armados forman parte del total: cambiar el tipo de envío o tildar/destildar el envío
    // recalcula el preview (y, si es un cambio real del operador, invalida la verificación crediticia
    // porque el monto cambió). El evento inicial de venta-envio.js sólo hidrata: no invalida.
    document.getElementById('envio-tipo')?.addEventListener('change', function () {
        invalidarVerificacionCrediticia();
        recalcularTotales();
    });
    document.addEventListener('venta:envio-toggle', function (e) {
        if (!e.detail?.inicial) invalidarVerificacionCrediticia();
        recalcularTotales();
    });

    cargarConfiguracionPagosGlobal();
    onTipoPagoChange(true);
    renderDetalles();
    recalcularTotales();
    consultarUnidadesDeLineas();

})();
