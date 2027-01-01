// Cotizador de «Nueva venta» (Venta/Create) y de «Cotización»: arma el pedido, muestra lo que calcula /api/cotizacion/* y lo guarda, lo cobra
// o lo deja para completar. Los importes salen siempre del servidor: acá no se suma ni se recalcula ningún total.
(function () {
    'use strict';

    const root = document.querySelector('[data-cotizacion-simulador]');
    if (!root) return;

    const theBury = window.TheBury || {};
    const { formatCurrency, formatUsd } = theBury;

    // VENTA-SERVICIOS-01: precios globales de envío y armado (Configuración → Envíos y armados). Sólo
    // para mostrar importes; el servidor los vuelve a resolver al simular y al guardar.
    const serviciosVenta = (function () {
        try {
            const raw = document.getElementById('cotizacion-servicios-json')?.value;
            return raw ? JSON.parse(raw) : [];
        } catch {
            return [];
        }
    })();
    const armadosDisponibles = serviciosVenta.filter(s => !s.envio);
    const enviosDisponibles = serviciosVenta.filter(s => s.envio);
    const ARMADO_CAJA_CERRADA = 'caja-cerrada';

    const state = {
        productos: [],
        // Unidades físicas en stock por producto: { [productoId]: 'cargando' | 'error' | Array }. La cotización no reserva stock: se
        // vuelve a validar al crear la venta.
        unidadesCache: {},
        simSeq: 0,
        errorCalculo: false,
        clienteSeleccionado: null,
        ultimaSimulacion: null,
        opcionSeleccionada: null,
        // Fila elegida completa (opcion + plan): la barra necesita nombre, cuotas y total, no sólo las claves de opcionSeleccionada.
        seleccionRow: null,
        // La que eligió el operador: se conserva al recalcular. Sin elección propia, se propone la recomendada o la más barata.
        elegidaKey: null,
        planAbiertoKey: null,
        // VENTA-COTIZACION-EXCEPCION-01: plan de crédito personal con una excepción documental pedida: { key, medioPago, plan,
        // cantidadCuotas, motivo }. Nunca es una selección válida: la autoriza el servidor al crear la venta. Cualquier cambio de
        // contexto la descarta (invalidarSimulacion).
        excepcion: null,
        // Botón del pie del detalle del plan: 'elegir' | 'excepcion' | 'excepcion-vigente' | 'bloqueado'.
        planDrawerMode: 'elegir',
        // Datos de la factura elegidos en #modal-facturar-config: { tipo, puntoVenta, fechaEmision }. La factura se emite al cobrar.
        facturarConfig: null,
        facturaPreview: null,
        facturaPreviewCotizacionId: null,
        // Reentrancia de los tres caminos que escriben: verificar antes de cobrar, cobrar y completar después.
        verificando: false,
        confirmando: false,
        completando: false,
        pendingDeleteIndex: null,
        cotizacionGuardadaId: null,
        cotizacionGuardadaClienteId: null,
        // Última cotización guardada: { data, huella, convertida, aPedido }. Ver guardarParaContinuar().
        intentoGuardado: null,
        huellaUltimoGuardado: null,
        busy: false,
        // Formas de pago con todos sus planes a la vista y orden en el que quedaron en la tabla.
        gruposAbiertos: new Set(),
        ordenEnTabla: [],
        // Aptitud para crédito personal: se consulta una vez por cliente y monto (evaluarAptitudCredito).
        aptitud: null,
        aptitudClienteId: null,
        aptitudMonto: null,
        aptitudToken: 0
    };

    // Los permisos sólo evitan ofrecer lo que el servidor va a rechazar: él los vuelve a exigir.
    const puedeExcepcionDocumental = root.dataset.puedeExcepcionDocumental === 'true';
    const puedeFacturar = root.dataset.puedeFacturar === 'true';
    const puedeCobrar = root.dataset.puedeCobrar === 'true';
    const puedePrepararCredito = root.dataset.puedePrepararCredito === 'true';
    // Venta/Confirmar exige ventas.confirm y ventas.create: el vendedor deja el contrato listo y el cajero confirma.
    const puedeConfirmarCredito = root.dataset.puedeConfirmarCredito === 'true';
    // DESCUENTO-PERMISO-01: sólo 'true' muestra y envía descuentos.
    const puedeDescuentos = root.dataset.puedeDescuentos === 'true';

    const urls = {
        simular: root.dataset.simularUrl || '/api/cotizacion/simular',
        guardar: root.dataset.guardarUrl || '/api/cotizacion/guardar',
        productos: root.dataset.productosUrl || '/Cotizacion/BuscarProductos',
        productoResumen: root.dataset.productoResumenUrl || '/Cotizacion/ProductoResumen',
        clientes: root.dataset.clientesUrl || '/Cotizacion/BuscarClientes',
        convertirBase: root.dataset.convertirBaseUrl || '/api/cotizacion',
        ventaEdit: root.dataset.ventaEditUrl || '/Venta/Edit/',
        ventaDetails: root.dataset.ventaDetailsUrl || '/Venta/Details/',
        ventaFacturar: root.dataset.ventaFacturarUrl || '/Venta/Facturar/',
        aptitudCredito: root.dataset.aptitudCreditoUrl || '/api/cotizacion/aptitud-credito',
        caja: root.dataset.cajaUrl || '/Caja'
    };

    const $ = (selector) => root.querySelector(selector);
    const $$ = (selector) => Array.from(root.querySelectorAll(selector));

    const els = {
        feedback: $('#cotizacion-feedback'),
        productoBuscar: $('#cotizacion-producto-buscar'),
        productosDropdown: $('#cotizacion-productos-dropdown'),
        productosTbody: $('#cotizacion-productos-tbody'),
        productosVacio: $('#cotizacion-productos-vacio'),
        clienteBuscador: $('#cotizacion-cliente-buscador'),
        clienteBuscar: $('#cotizacion-cliente-buscar'),
        clientesDropdown: $('#cotizacion-clientes-dropdown'),
        clienteId: $('#cotizacion-cliente-id'),
        clienteSeleccionado: $('#cotizacion-cliente-seleccionado'),
        clienteNombre: $('#cotizacion-cliente-nombre'),
        clienteDoc: $('#cotizacion-cliente-doc'),
        aptitudCredito: $('#cotizacion-aptitud-credito'),
        contactoLibre: $('#cotizacion-contacto-libre'),
        limpiarCliente: $('#cotizacion-limpiar-cliente'),
        nombreLibre: $('#cotizacion-nombre-libre'),
        telefonoLibre: $('#cotizacion-telefono-libre'),
        dniLibre: $('#cotizacion-dni-libre'),
        tipoDocumentoLibre: $('#cotizacion-tipo-documento-libre'),
        condicionesResumen: $('[data-cotizacion-condiciones-resumen]'),
        descuentoGralPct: $('#cotizacion-descuento-gral-pct'),
        descuentoGralImporte: $('#cotizacion-descuento-gral-importe'),
        descuentosAmbos: $('[data-descuentos-ambos]'),
        anticipo: $('#cotizacion-anticipo'),
        fechaVencimiento: $('#cotizacion-fecha-vencimiento'),
        observaciones: $('#cotizacion-observaciones'),
        retiraLocal: $('#cotizacion-retira-local'),
        tieneEnvio: $('#cotizacion-tiene-envio'),
        envio: $('#cotizacion-envio'),
        envioTipo: $('#cotizacion-envio-tipo'),
        envioDestinatario: $('#cotizacion-envio-destinatario'),
        envioDomicilio: $('#cotizacion-envio-domicilio'),
        envioTelefono: $('#cotizacion-envio-telefono'),
        envioLocalidad: $('#cotizacion-envio-localidad'),
        envioProvincia: $('#cotizacion-envio-provincia'),
        envioCp: $('#cotizacion-envio-cp'),
        envioTransportista: $('#cotizacion-envio-transportista'),
        envioFecha: $('#cotizacion-envio-fecha'),
        envioObservaciones: $('#cotizacion-envio-observaciones'),
        facturarBloque: $('[data-puede-facturar-bloque]'),
        facturarCheckbox: $('#cotizacion-facturar'),
        facturarResumen: $('#cotizacion-facturar-resumen'),
        facturarResumenTexto: $('#cotizacion-facturar-resumen-texto'),
        facturarEditar: $('#cotizacion-facturar-editar'),
        facturarCancelar: $('#cotizacion-facturar-cancelar'),
        facturarGuardar: $('#cotizacion-facturar-guardar'),
        // Campos del parcial compartido Views/Venta/_FacturaCamposEmision.cshtml, con el prefijo «cotizacion-factura-».
        facturaSubtotal: $('#cotizacion-factura-subtotal'),
        facturaIva: $('#cotizacion-factura-iva'),
        facturaTotal: $('#cotizacion-factura-total'),
        facturaAlicuotasSection: $('#cotizacion-factura-alicuotas-section'),
        facturaAlicuotasTbody: $('#cotizacion-factura-alicuotas-tbody'),
        facturaTipo: $('#cotizacion-factura-tipo-factura'),
        facturaPuntoVenta: $('#cotizacion-factura-punto-venta'),
        facturaFecha: $('#cotizacion-factura-fecha-emision'),
        facturaResumenComercial: $('#cotizacion-factura-resumen-comercial'),
        confirmarResumen: $('#cotizacion-confirmar-resumen'),
        confirmarAceptarLabel: $('[data-confirmar-aceptar-label]'),
        confirmarAceptar: $('#cotizacion-confirmar-aceptar'),
        confirmarCancelar: $('#cotizacion-confirmar-cancelar'),
        simular: $('#cotizacion-simular'),
        guardar: $('#cotizacion-guardar'),
        completar: $('#btn-cotizar-siguiente'),
        continuar: $('#cotizacion-continuar'),
        continuarLabel: $('[data-continuar-label]'),
        bloqueos: $('#cotizacion-bloqueos'),
        bloqueosTitulo: $('#cotizacion-bloqueos-titulo'),
        bloqueosLista: $('#cotizacion-bloqueos-lista'),
        seleccionResumen: $('#cotizacion-seleccion-resumen'),
        seleccionTotal: $('#cotizacion-seleccion-total-a-cobrar'),
        quitarNombre: $('#cotizacion-quitar-nombre'),
        quitarConfirm: $('#cotizacion-quitar-confirm'),
        pagosError: $('#cotizacion-pagos-error'),
        resultadosVacio: $('#cotizacion-resultados-vacio'),
        resultados: $('#cotizacion-resultados'),
        resultadosTbody: $('#cotizacion-resultados-tbody'),
        avisos: $('#cotizacion-avisos'),
        medios: $('#cotizacion-medios'),
        resultadosOrdenReset: $('#cotizacion-orden-reset'),
        totalesBar: $('#cotizacion-totales-bar'),
        // Desglose del total
        desglose: $('#cotizacion-desglose'),
        subtotal: $('#cotizacion-subtotal'),
        segDescuento: $('#cotizacion-seg-descuento'),
        descuento: $('#cotizacion-descuento'),
        segTotalBase: $('#cotizacion-seg-total-base'),
        totalBase: $('#cotizacion-total-base'),
        segArmados: $('#cotizacion-seg-armados'),
        armadosImporte: $('#cotizacion-armados-importe'),
        segEnvio: $('#cotizacion-seg-envio'),
        envioImporte: $('#cotizacion-envio-importe'),
        segTotalACobrar: $('#cotizacion-seg-total-a-cobrar'),
        totalACobrar: $('#cotizacion-total-a-cobrar'),
        segRecargo: $('#cotizacion-seg-recargo'),
        recargoEtiqueta: $('#cotizacion-recargo-etiqueta'),
        recargo: $('#cotizacion-recargo'),
        // Detalle del plan
        planTitulo: $('#plan-title'),
        planTotal: $('#plan-total'),
        planRecargo: $('#plan-recargo'),
        planRecargoLabel: $('#plan-recargo-label'),
        planCreditoFuente: $('#plan-credito-fuente'),
        planCreditoPrecio: $('#plan-credito-precio'),
        planCreditoAnticipo: $('#plan-credito-anticipo'),
        planCreditoSaldo: $('#plan-credito-saldo'),
        planCreditoImporteRecargo: $('#plan-credito-importe-recargo'),
        planCreditoTotalFinanciado: $('#plan-credito-total-financiado'),
        planCreditoVector: $('#plan-credito-vector'),
        planCreditoCuotasSinRecargo: $('#plan-credito-cuotas-sin-recargo'),
        planCreditoCuotasTablaBody: $('#plan-credito-cuotas-tabla-body'),
        planElegibilidad: $('#plan-elegibilidad'),
        planElegirDrawer: $('[data-cotizacion-elegir-drawer]'),
        planExcepcionPanel: $('#plan-excepcion-panel'),
        planExcepcionFormulario: $('#plan-excepcion-formulario'),
        planExcepcionMotivo: $('#plan-excepcion-motivo'),
        planExcepcionConfirmar: $('[data-cotizacion-excepcion-confirmar]'),
        planExcepcionCancelar: $('[data-cotizacion-excepcion-cancelar]'),
        planExcepcionResumenWrap: $('#plan-excepcion-resumen-wrap'),
        planExcepcionResumen: $('#plan-excepcion-resumen')
    };

    const show = theBury.show || function (el) { el?.classList.remove('hidden'); };
    const hide = theBury.hide || function (el) { el?.classList.add('hidden'); };
    const mostrarSi = (el, visible) => (visible ? show(el) : hide(el));
    const texto = (el, valor) => { if (el) el.textContent = valor; };

    function esc(value) {
        return String(value ?? '')
            .replaceAll('&', '&amp;')
            .replaceAll('<', '&lt;')
            .replaceAll('>', '&gt;')
            .replaceAll('"', '&quot;')
            .replaceAll("'", '&#39;');
    }

    function parsePositiveInt(value) {
        const number = parseInt(value, 10);
        return Number.isFinite(number) && number > 0 ? number : null;
    }

    function parseNonNegativeDecimal(value) {
        const n = parseFloat(value);
        return Number.isFinite(n) && n >= 0 ? n : null;
    }

    function normalize(value) {
        if (theBury.normalizeText) return theBury.normalizeText(value);
        return String(value || '').toLowerCase();
    }

    // El DNI con separador de miles; un CUIT ya viene con el suyo.
    function formatDocumento(value) {
        const raw = String(value ?? '').trim();
        if (!raw) return '-';
        return /^\d+$/.test(raw) ? raw.replace(/\B(?=(\d{3})+(?!\d))/g, '.') : raw;
    }

    // Documento de un cliente registrado como lo arma el servidor («DNI 30.123.456», «Pasaporte AAA123456»).
    function documentoCliente(cliente) {
        return cliente.documentoTexto || `${cliente.tipoDocumento || 'DNI'} ${formatDocumento(cliente.numeroDocumento)}`;
    }

    // Regla del tipo elegido para el contacto sin registrar (data-ident-* de la opción, Views/Shared/_TipoDocumentoOpciones.cshtml).
    function tipoDocumentoLibre() {
        const opcion = els.tipoDocumentoLibre?.selectedOptions?.[0];
        const d = opcion?.dataset || {};
        return {
            codigo: opcion?.value || 'DNI',
            abrev: d.identAbrev || 'DNI',
            patron: d.identPatron || '[0-9]{7,8}'
        };
    }

    function debounce(fn, ms) {
        let timer = null;
        return function (...args) {
            window.clearTimeout(timer);
            timer = window.setTimeout(() => fn.apply(this, args), ms);
        };
    }

    async function fetchJson(url, options) {
        const response = await fetch(url, options);
        if (!response.ok) {
            let message = `HTTP ${response.status}`;
            let preciosCambiaron = false;
            let configurar = null;
            try {
                const data = await response.json();
                message = data.error || data.title || message;
                preciosCambiaron = data.preciosCambiaron === true;
                configurar = data.configurar ?? null;
            } catch {
                // Keep HTTP fallback.
            }
            const error = new Error(message);
            error.preciosCambiaron = preciosCambiaron;
            // B-9: «Configurar…» junto al rechazo, si el servidor lo mandó.
            error.configurar = configurar;
            throw error;
        }
        return response.json();
    }

    // Mientras se calcula o se guarda, ninguna acción se puede repetir.
    function actualizarBotones() {
        const ocupado = state.busy || state.verificando || state.confirmando || state.completando;
        [els.simular, els.guardar, els.completar, els.continuar].forEach(boton => { if (boton) boton.disabled = ocupado; });
    }

    function setBusy(value) {
        state.busy = value;
        actualizarBotones();
    }

    // Un botón deshabilitado mientras trabajaba pierde el foco: vuelve a él si nadie más lo tomó.
    function devolverFoco(boton) {
        if (document.activeElement === document.body) boton?.focus({ preventScroll: true });
    }

    // Aviso sobre la barra. Queda hasta la próxima acción: hay que tener tiempo de leerlo. acciones: [{ id, texto, href | alPulsar }].
    function showFeedback(message, tone, acciones = []) {
        if (!els.feedback || !message) return;
        els.feedback.className = `alert-erp alert-erp-${{ error: 'error', warning: 'warning', ok: 'success' }[tone] || 'info'}`;
        const mensaje = document.createElement('span');
        mensaje.textContent = message;
        els.feedback.replaceChildren(mensaje, ...acciones.map(({ id, texto: rotulo, href, alPulsar }) => {
            const accion = document.createElement(href ? 'a' : 'button');
            if (id) accion.id = id;
            if (href) accion.href = href; else accion.type = 'button';
            accion.className = 'erp-enlace';
            accion.textContent = rotulo;
            if (alPulsar) accion.addEventListener('click', alPulsar);
            return accion;
        }));
    }

    function clearFeedback() {
        if (!els.feedback) return;
        els.feedback.className = 'hidden';
        els.feedback.replaceChildren();
    }

    /* ---------------------------------------------------------------------
       Lo que falta para seguir: el mensaje va junto a su control (#<id>-error) y el foco, al primero
    --------------------------------------------------------------------- */
    function ponerError(control, mensaje) {
        texto(document.getElementById(`${control.id}-error`), mensaje);
        control.setAttribute('aria-invalid', 'true');
    }

    function quitarError(control) {
        if (!control?.hasAttribute('aria-invalid')) return;
        control.removeAttribute('aria-invalid');
        texto(document.getElementById(`${control.id}-error`), '');
    }

    function contactoFaltante() {
        const faltan = [];
        if (!els.nombreLibre?.value.trim()) faltan.push([els.nombreLibre, 'Escribí el nombre.']);
        // Solo la forma (el servidor valida igual, incluido el dígito verificador del CUIT y el CUIL).
        const tipoDoc = tipoDocumentoLibre();
        const numeroDoc = (els.dniLibre?.value || '').replace(/[\s.\-/_]/g, '').toUpperCase();
        // La regla del tipo ya está escrita debajo del campo (#cotizacion-dni-libre-ayuda): el error no la repite.
        if (!numeroDoc) faltan.push([els.dniLibre, 'Escribí el número de documento.']);
        else if (!new RegExp(`^(?:${tipoDoc.patron})$`).test(numeroDoc)) faltan.push([els.dniLibre, 'Revisá el número: no cumple la regla de arriba.']);
        if (!/\d/.test(els.telefonoLibre?.value || '')) faltan.push([els.telefonoLibre, 'Escribí un teléfono.']);
        return faltan;
    }

    // cliente: 'registrado' | 'contacto' (registrado o con nombre, DNI y teléfono) | null (no hace falta).
    // Devuelve true si faltaba algo.
    function reclamarFaltantes({ cliente = null, envioCompleto = false, formaDePago = false } = {}) {
        const faltan = [];
        const pedir = (control, mensaje) => {
            if (!control) return;
            ponerError(control, mensaje);
            faltan.push(control);
        };

        if (state.productos.length === 0) pedir(els.productoBuscar, 'Agregá un producto.');
        state.productos.forEach((p, index) => {
            if (!faltaUnidad(p)) return;
            const select = document.getElementById(`cotizacion-unidad-${index}`);
            if (!select) return;
            ponerError(select, !select.disabled ? 'Elegí el número de serie.' : ({
                cargando: 'Los números de serie se están cargando.',
                error: 'No se pudieron cargar los números de serie. Quitá el producto y volvé a agregarlo.'
            }[state.unidadesCache[p.productoId]] || 'No hay unidades disponibles de este producto.'));
            faltan.push(select.disabled ? els.productosTbody.querySelector(`[data-cotizacion-eliminar-index="${index}"]`) : select);
        });

        if (cliente && !state.clienteSeleccionado?.id) {
            const datos = contactoFaltante();
            const empezado = datos.length < 3 || els.contactoLibre?.open;
            if (cliente === 'registrado') {
                pedir(els.clienteBuscar, empezado
                    ? 'Para esto el cliente tiene que estar registrado. Buscalo acá.'
                    : 'Elegí un cliente registrado.');
            } else if (!empezado) {
                pedir(els.clienteBuscar, 'Elegí un cliente. Si no está registrado, cargá sus datos más abajo.');
            } else {
                if (datos.length && els.contactoLibre) els.contactoLibre.open = true;
                datos.forEach(([control, mensaje]) => pedir(control, mensaje));
            }
        }

        if (els.tieneEnvio?.checked) {
            if (!els.envioTipo?.value) pedir(els.envioTipo, 'Elegí el tipo de envío.');
            if (envioCompleto && !els.envioDestinatario?.value.trim()) pedir(els.envioDestinatario, 'Escribí quién recibe.');
            if (envioCompleto && !els.envioDomicilio?.value.trim()) pedir(els.envioDomicilio, 'Escribí el domicilio.');
        }

        if (formaDePago && puedeCalcular() && !state.seleccionRow?.plan && !state.excepcion) {
            texto(els.pagosError, 'Elegí una forma de pago.');
            faltan.push(els.resultadosTbody?.querySelector('[data-cotizacion-elegir]') || els.pagosError);
        }

        const primero = faltan.find(Boolean);
        if (!primero) return false;
        const suave = !window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
        primero.scrollIntoView({ block: 'center', behavior: suave ? 'smooth' : 'auto' });
        primero.focus({ preventScroll: true });
        return true;
    }

    // Paso previo de todo lo que guarda: importes calculados con lo que se ve y nada pendiente en pantalla.
    async function listoPara(requisitos) {
        clearFeedback();
        renderBloqueos([]);
        // Una cantidad mal escrita se rechaza al salir del campo, o sea, al tocar este botón: se vuelve a ella en vez de seguir con la anterior.
        const rechazada = !state.ultimaSimulacion && els.productosTbody?.querySelector('[data-cotizacion-cantidad-index][aria-describedby]');
        if (rechazada) {
            rechazada.focus();
            return false;
        }
        if (puedeCalcular()) {
            if (!state.ultimaSimulacion) await simular();
            if (!state.ultimaSimulacion) return false;
            if (!state.ultimaSimulacion.exitoso) {
                mostrarErroresDeCalculo(state.ultimaSimulacion);
                return false;
            }
        }
        return !reclamarFaltantes(requisitos);
    }

    /* ---------------------------------------------------------------------
       Productos
    --------------------------------------------------------------------- */
    // Descuento de una línea: el modo que se ve es el elegido o, sin elegir, «$» sólo si trae importe y no porcentaje.
    function descModoDe(producto) {
        if (producto.descModo === 'pct' || producto.descModo === 'importe') return producto.descModo;
        return (Number(producto.descuentoImporte) > 0 && !(Number(producto.descuentoPorcentaje) > 0)) ? 'importe' : 'pct';
    }

    // Marca el modo que tiene un descuento cargado y no se está viendo.
    function marcarDescuentoCargado(input, modo, valor) {
        input.closest('.dto-control')
            ?.querySelector(`[data-cotizacion-dto-modo="${modo}"]`)
            ?.classList.toggle('has-value', Number(valor) > 0);
    }

    function renderProductos() {
        if (!els.productosTbody) return;
        // Un importe todavía sin aclarar («1.500») conserva su campo: del estado saldría 1,5, sin el aviso que frena el guardado.
        const sinAclarar = new Map();
        els.productosTbody.querySelectorAll('[data-cotizacion-desc-importe-index]').forEach(input => {
            if (window.montoSinCorregir?.(input)) sinAclarar.set(input.productoDeLaLinea, input);
        });
        els.productosTbody.replaceChildren();
        mostrarSi(els.productosVacio, state.productos.length === 0);

        state.productos.forEach((producto, index) => {
            const nombre = producto.nombre || `Producto ${producto.productoId}`;
            const article = document.createElement('article');
            article.className = 'cart-row';
            article.setAttribute('aria-label', nombre);
            // Los dos campos de descuento (% y $) están siempre en la página; el selector sólo decide cuál se ve.
            const modo = descModoDe(producto);
            const fijo = producto.productoUnidadId;
            article.innerHTML = `
                <div class="cart-row__main">
                    <div class="cart-row__info">
                        <p class="cart-row__nombre">${esc(nombre)}</p>
                        ${producto.codigo ? `<p class="cotz-nota">${esc(producto.codigo)}</p>` : ''}
                    </div>
                    <div class="qty-step">
                        <button type="button" aria-label="Restar" data-action="call" data-fn="stepRow" data-args='["$el",-1]'${fijo ? ' disabled' : ''}>−</button>
                        <input type="number" class="input-erp" min="1"${fijo ? ' max="1" readonly' : ''} value="${producto.cantidad}" data-cotizacion-cantidad-index="${index}" aria-label="Cantidad">
                        <button type="button" aria-label="Sumar" data-action="call" data-fn="stepRow" data-args='["$el",1]'${fijo ? ' disabled' : ''}>+</button>
                    </div>
                    <div class="cart-row__precio" data-cotizacion-precio-index="${index}">${precioLineaHtml(producto)}</div>
                    <button type="button" data-cotizacion-eliminar-index="${index}" class="btn-erp-ghost btn-erp-sm" aria-label="Quitar ${esc(nombre)}">Quitar</button>
                </div>
                <div class="cart-row__extra">${renderArmadoLinea(producto, index)}${renderUnidadLinea(producto, index)}${!puedeDescuentos ? '' : `
                    <div class="cart-row__campo">
                        <span class="cart-row__label">Descuento</span>
                        <div class="dto-control">
                            <div class="dto-toggle" role="group" aria-label="Tipo de descuento">
                                <button type="button" data-cotizacion-dto-modo="pct" data-index="${index}" aria-pressed="${modo === 'pct'}" class="${Number(producto.descuentoPorcentaje) > 0 ? 'has-value' : ''}" aria-label="Descuento en porcentaje">%</button>
                                <button type="button" data-cotizacion-dto-modo="importe" data-index="${index}" aria-controls="cotizacion-desc-importe-${index}" aria-pressed="${modo === 'importe'}" class="${Number(producto.descuentoImporte) > 0 ? 'has-value' : ''}" aria-label="Descuento en pesos">$</button>
                            </div>
                            <input type="number" value="${producto.descuentoPorcentaje ?? ''}" min="0" max="100" step="0.01" placeholder="0" data-cotizacion-desc-pct-index="${index}" aria-label="Descuento porcentaje producto" class="input-erp${modo === 'pct' ? '' : ' hidden'}">
                            <input type="number" value="${producto.descuentoImporte ?? ''}" min="0" step="0.01" placeholder="0" id="cotizacion-desc-importe-${index}" data-cotizacion-desc-importe-index="${index}" aria-label="Descuento importe producto" class="input-erp${modo === 'importe' ? '' : ' hidden'}">
                        </div>
                    </div>`}
                </div>`;
            els.productosTbody.appendChild(article);

            const campo = article.querySelector('[data-cotizacion-desc-importe-index]');
            if (!campo) return;
            campo.productoDeLaLinea = producto;
            const previo = sinAclarar.get(producto);
            if (!previo) return;
            previo.id = campo.id;
            previo.dataset.cotizacionDescImporteIndex = String(index);
            previo.classList.toggle('hidden', modo !== 'importe');
            campo.replaceWith(previo, ...(previo._irAviso ? [previo._irAviso] : []));
        });
    }

    // Armado opcional por línea: "Sin armado" (vacío), "Caja cerrada" (explícito, sin costo) o un
    // Armado N.º 1..6. Se cobra por unidad (precio × cantidad).
    function valorArmadoSeleccionado(p) {
        if (p.entregaCajaCerrada) return ARMADO_CAJA_CERRADA;
        return p.tipoArmado ? String(p.tipoArmado) : '';
    }

    function costoArmado(armado, cantidad) {
        return armado.precio > 0 ? `${cantidad} × ${formatCurrency(armado.precio)} = ${formatCurrency(armado.precio * cantidad)}` : 'Sin costo';
    }

    function renderArmadoLinea(p, index) {
        if (armadosDisponibles.length === 0) return '';
        const valor = valorArmadoSeleccionado(p);
        const opciones = armadosDisponibles.map(a =>
            `<option value="${a.tipo}"${valor === String(a.tipo) ? ' selected' : ''}>${esc(a.nombre)}${a.precio > 0 ? ' · ' + esc(precioCorto(a.precio)) : ''}</option>`
        ).join('');
        const elegido = armadosDisponibles.find(a => String(a.tipo) === valor);
        const costo = elegido ? `<span class="cart-row__armado-costo cotz-nota">${esc(costoArmado(elegido, p.cantidad))}</span>` : '';
        return `
                    <div class="cart-row__campo">
                        <label class="cart-row__label" for="cotizacion-armado-${index}">Armado</label>
                        <select id="cotizacion-armado-${index}" class="select-erp" data-cotizacion-armado-index="${index}">
                            <option value=""${valor === '' ? ' selected' : ''}>Sin armado</option>
                            <option value="${ARMADO_CAJA_CERRADA}"${valor === ARMADO_CAJA_CERRADA ? ' selected' : ''}>Se entrega en caja cerrada</option>
                            ${opciones}
                        </select>
                        ${costo}
                    </div>`;
    }

    // Unidad física por línea: mismo endpoint y misma regla que Venta/Create (RequiereNumeroSerie
    // exige elegir una; el resto sólo la ofrece si hay unidades en stock). La cotización no reserva
    // la unidad — sólo la referencia; se revalida y se marca Vendida recién al convertir a Venta.
    async function cargarUnidadesParaProducto(productoId) {
        if (state.unidadesCache[productoId] && state.unidadesCache[productoId] !== 'error') return;
        state.unidadesCache[productoId] = 'cargando';
        try {
            const unidades = await fetchJson(`/api/productos/${productoId}/unidades-disponibles`);
            state.unidadesCache[productoId] = unidades || [];
        } catch {
            state.unidadesCache[productoId] = 'error';
        }
        renderProductos();
    }

    function formatearUnidad(u) {
        const codigo = u.codigoInternoUnidad || u.CodigoInternoUnidad || '';
        const serie = u.numeroSerie || u.NumeroSerie;
        return serie ? `${codigo} · NS ${serie}` : codigo;
    }

    function renderUnidadLinea(p, index) {
        if (!p.requiereNumeroSerie && !(Number(p.unidadesEnStock) > 0)) return '';

        const cache = state.unidadesCache[p.productoId];
        const elegidasEnOtrasLineas = new Set(
            state.productos
                .filter((otro, i) => i !== index && otro.productoUnidadId)
                .map(otro => Number(otro.productoUnidadId))
        );

        let opcionesHtml = '';
        let disabled = false;
        if (cache === 'cargando' || cache === undefined) {
            opcionesHtml = '<option value="">Cargando unidades…</option>';
            disabled = true;
        } else if (cache === 'error') {
            opcionesHtml = '<option value="">No se pudieron cargar las unidades</option>';
            disabled = true;
        } else {
            const disponibles = cache.filter(u => !elegidasEnOtrasLineas.has(Number(u.id)) || Number(u.id) === Number(p.productoUnidadId));
            if (disponibles.length === 0) {
                opcionesHtml = '<option value="">Sin unidades disponibles</option>';
                disabled = true;
            } else {
                const placeholder = p.requiereNumeroSerie ? 'Elegí el número de serie' : 'Cualquiera';
                opcionesHtml = `<option value=""${!p.productoUnidadId ? ' selected' : ''}>${esc(placeholder)}</option>` +
                    disponibles.map(u =>
                        `<option value="${u.id}"${Number(p.productoUnidadId) === Number(u.id) ? ' selected' : ''}>${esc(formatearUnidad(u))}</option>`
                    ).join('');
            }
        }

        return `
                    <div class="cart-row__campo">
                        <label class="cart-row__label" for="cotizacion-unidad-${index}">Número de serie${p.requiereNumeroSerie ? '' : ' (opcional)'}</label>
                        <select id="cotizacion-unidad-${index}" class="select-erp" data-cotizacion-unidad-index="${index}" aria-describedby="cotizacion-unidad-${index}-error"${disabled ? ' disabled' : ''}>
                            ${opcionesHtml}
                        </select>
                        <p id="cotizacion-unidad-${index}-error" class="erp-campo__error"></p>
                    </div>`;
    }

    // El servidor no cotiza ni vende un producto con número de serie sin su unidad elegida: mientras falte no hay qué calcular.
    const faltaUnidad = (p) => p.requiereNumeroSerie && !p.productoUnidadId;
    const puedeCalcular = () => state.productos.length > 0 && !state.productos.some(faltaUnidad);

    function mostrarSinResultados(mensaje) {
        hide(els.resultados);
        texto(els.resultadosVacio, mensaje);
        show(els.resultadosVacio);
    }

    function previewBase() {
        return state.productos.reduce((acc, p) => acc + Number(p.precioUnitario) * Number(p.cantidad), 0);
    }

    // Cualquier cambio de producto, cliente, entrega o condición deja viejo lo calculado: se descarta y se vuelve a pedir solo.
    function invalidarSimulacion() {
        state.ultimaSimulacion = null;
        state.errorCalculo = false;
        state.opcionSeleccionada = null;
        state.seleccionRow = null;
        resetExcepcion();
        // El IVA mostrado es de la última cotización guardada: se pide de nuevo al abrir los datos de la factura.
        state.facturaPreview = null;
        state.facturaPreviewCotizacionId = null;
        resetGuardado();
        renderBloqueos([]);
        texto(els.pagosError, '');
        const calculando = puedeCalcular();
        els.totalesBar?.setAttribute('aria-busy', String(calculando));
        els.resultados?.setAttribute('aria-busy', String(calculando));
        if (calculando) hide(els.resultadosVacio);
        else mostrarSinResultados(state.productos.length ? 'Elegí el número de serie para ver cuánto se paga con cada una.' : 'Agregá un producto para ver cuánto se paga con cada una.');
        renderSeleccionBar();
        state.simSeq++;
        programarAutoSimular();
    }

    // Las ráfagas (escribir un importe, tocar + varias veces) se agrupan en un solo cálculo.
    let autoSimularTimer = null;
    function programarAutoSimular() {
        clearTimeout(autoSimularTimer);
        if (!puedeCalcular()) return;
        autoSimularTimer = setTimeout(() => {
            if (state.busy) { programarAutoSimular(); return; }
            simular();
        }, 500);
    }

    /* ---------------------------------------------------------------------
       Barra: forma elegida y total a cobrar, tal cual los calculó el servidor
    --------------------------------------------------------------------- */
    function renderSeleccionBar() {
        actualizarBotones();
        renderDesglose();
        const row = state.seleccionRow?.plan ? state.seleccionRow : null;
        const excepcion = row ? null : state.excepcion;
        const plan = row?.plan || (excepcion ? findRowByKey(excepcion.key)?.plan : null);

        // Una venta en dólares se cobra al completarla (el servidor no la cobra desde acá): no se ofrece lo que siempre se rechaza.
        const enUsd = monedaPresupuesto() === 1;
        const soloCompletar = enUsd && !esFlujoCreditoPersonal();
        texto(els.continuarLabel, esFlujoCreditoPersonal() ? 'Seguir con el crédito'
            : soloCompletar ? 'Pasar a venta'
                : state.facturarConfig ? 'Cobrar y facturar' : 'Cobrar ahora');
        // Sin permiso para cobrar no se ofrece. Con crédito personal el mismo botón prepara las cuotas y el contrato: ahí sí.
        const ofreceContinuar = (puedeCobrar || (puedePrepararCredito && esFlujoCreditoPersonal())) && !(soloCompletar && els.completar);
        if (puedeFacturar) mostrarSi(els.facturarBloque, !soloCompletar);
        $$('[data-solo-en-dolares]').forEach((el) => mostrarSi(el, enUsd));
        $$('[data-solo-en-pesos]').forEach((el) => mostrarSi(el, !enUsd));
        mostrarSi(els.continuar, ofreceContinuar);
        const guardar = els.completar || els.guardar;
        guardar?.classList.toggle('btn-erp-primary', !ofreceContinuar);
        guardar?.classList.toggle('btn-erp-secondary', ofreceContinuar);
        // El total del plan ya incluye armado, envío y el recargo o descuento de la forma de pago.
        texto(els.seleccionTotal, plan ? formatCurrency(plan.total) : '—');
        theBury.mostrarTotalUsd(els.seleccionTotal?.closest('.erp-total'), enUsd ? plan?.totalUsd : null);

        if (excepcion) {
            texto(els.seleccionResumen, 'Crédito personal · excepción solicitada');
        } else if (row) {
            const autoriza = esCreditoPersonalMedio(row.opcion.medioPago) && aptitudTone(state.aptitud) === 'requiere-autorizacion';
            texto(els.seleccionResumen, `${nombreParaResumen(row)} · ${cuotasConValorTexto(plan)}${autoriza ? ' · requiere autorización' : ''}`);
        } else {
            texto(els.seleccionResumen, state.productos.length === 0 ? 'Agregá un producto'
                : !puedeCalcular() ? 'Elegí el número de serie'
                    : state.errorCalculo || state.ultimaSimulacion?.exitoso === false ? 'No se pudo calcular'
                        : state.ultimaSimulacion ? 'Elegí una forma de pago' : 'Calculando…');
        }
    }

    // De la tarjeta interesa la marca: el servidor la manda en plan.plan como «Visa · 3 cuotas».
    function nombreParaResumen(row) {
        return (esTarjetaMedio(row.opcion.medioPago) && nombrePlan(row)) || nombreMedio(row.opcion);
    }

    function cuotasConValorTexto(plan) {
        if (!(Number(plan.cantidadCuotas) > 1)) return '1 pago';
        const enUsd = monedaPresupuesto() === 1 && plan.valorCuotaUsd != null;
        return `${plan.cantidadCuotas} cuotas de ${enUsd ? formatUsd(plan.valorCuotaUsd) : formatCurrency(plan.valorCuota)}`;
    }

    // El envío se cotiza con su tipo (Ciudad o Rural); el importe lo pone el servidor.
    function hayEnvioGuardado() {
        return !!(els.tieneEnvio?.checked && els.envioTipo?.value);
    }

    // «Ver desglose»: sólo los renglones con importe, de lo que devolvió el servidor.
    function renderDesglose() {
        const s = state.ultimaSimulacion?.exitoso ? state.ultimaSimulacion : null;
        mostrarSi(els.desglose, s);
        if (!s) return;

        texto(els.subtotal, formatCurrency(s.subtotal));
        const hayDescuento = Number(s.descuentoTotal) > 0;
        texto(els.descuento, `−${formatCurrency(s.descuentoTotal)}`);
        texto(els.totalBase, formatCurrency(s.totalProductos ?? s.totalBase));
        mostrarSi(els.segDescuento, hayDescuento);
        mostrarSi(els.segTotalBase, hayDescuento);
        texto(els.armadosImporte, formatCurrency(s.totalArmados));
        mostrarSi(els.segArmados, Number(s.totalArmados) > 0);
        texto(els.envioImporte, formatCurrency(s.importeEnvio));
        mostrarSi(els.segEnvio, hayEnvioGuardado());
        const ajuste = recargoValor(state.seleccionRow?.plan);
        texto(els.totalACobrar, formatCurrency(s.totalBase));
        mostrarSi(els.segTotalACobrar, ajuste !== 0 && Number(s.totalBase) !== Number(s.subtotal));
        mostrarSi(els.segRecargo, ajuste !== 0);
        texto(els.recargoEtiqueta, ajuste > 0 ? 'Recargo de la forma de pago' : 'Descuento de la forma de pago');
        texto(els.recargo, pct(Math.abs(ajuste)));
    }

    // Lo guardado ya no es lo que se ve: hay que guardar otra vez.
    function resetGuardado() {
        if (state.cotizacionGuardadaId === null) return;
        state.cotizacionGuardadaId = null;
        state.cotizacionGuardadaClienteId = null;
        clearFeedback();
    }

    async function agregarProducto(producto, cantidad) {
        if (!producto?.id) return;
        const qty = parsePositiveInt(cantidad) || 1;

        const requiereNumeroSerie = !!producto.requiereNumeroSerie;
        const unidadesEnStock = Number(producto.unidadesEnStock) || 0;
        const existing = state.productos.find(p => p.productoId === Number(producto.id));
        if (existing) {
            existing.cantidad += qty;
        } else {
            state.productos.push({
                productoId: Number(producto.id),
                codigo: producto.codigo || '',
                nombre: producto.nombre || `Producto ${producto.id}`,
                cantidad: qty,
                precioUnitario: Number(producto.precioVenta) || 0,
                descuentoPorcentaje: null,
                descuentoImporte: null,
                tipoArmado: null,
                entregaCajaCerrada: false,
                requiereNumeroSerie,
                unidadesEnStock,
                productoUnidadId: null
            });
        }

        if (requiereNumeroSerie || unidadesEnStock > 0) cargarUnidadesParaProducto(Number(producto.id));

        if (els.productoBuscar) {
            els.productoBuscar.value = '';
            quitarError(els.productoBuscar);
            cerrarLista(els.productoBuscar, els.productosDropdown);
        }
        invalidarSimulacion();
        renderProductos();
    }

    function cerrarLista(input, lista) {
        hide(lista);
        input?.setAttribute('aria-expanded', 'false');
    }

    function abrirLista(input, lista, opciones, vacio) {
        if (!opciones.length) {
            const aviso = document.createElement('p');
            aviso.className = 'cotz-nota';
            aviso.setAttribute('role', 'option');
            aviso.setAttribute('aria-disabled', 'true');
            aviso.textContent = vacio;
            opciones = [aviso];
        }
        lista.replaceChildren(...opciones);
        show(lista);
        input?.setAttribute('aria-expanded', 'true');
    }

    function opcionDeLista(html, alElegir) {
        const boton = document.createElement('button');
        boton.type = 'button';
        boton.className = 'dropdown-item';
        boton.setAttribute('role', 'option');
        boton.innerHTML = html;
        boton.addEventListener('click', alElegir);
        return boton;
    }

    async function buscarProductos() {
        const term = els.productoBuscar?.value?.trim() || '';
        if (term.length < 2) {
            cerrarLista(els.productoBuscar, els.productosDropdown);
            return;
        }

        try {
            const data = await fetchJson(`${urls.productos}?term=${encodeURIComponent(term)}&take=12`);
            renderDropdownProductos(data || []);
        } catch {
            renderDropdownProductos([], 'No se pudieron buscar productos.');
        }
    }

    // Mismo criterio de stock que la venta: sin stock, o en el mínimo o por debajo. El cotizador también lista lo que no tiene stock.
    const UMBRAL_STOCK_BAJO_SIN_MINIMO = 3;

    function calcularEstadoStock(producto) {
        const disponible = producto.requiereNumeroSerie
            ? Number(producto.unidadesEnStock ?? 0)
            : Number(producto.stockActual ?? 0);

        if (!(disponible > 0)) return { estado: 'sin-stock', etiqueta: 'Sin stock' };

        const minimo = Number(producto.stockMinimo ?? 0);
        const umbral = minimo > 0 ? minimo : UMBRAL_STOCK_BAJO_SIN_MINIMO;
        if (disponible <= umbral) return { estado: 'stock-bajo', etiqueta: `Stock bajo (${disponible})` };

        return { estado: 'ok', etiqueta: '' };
    }

    function renderDropdownProductos(productos, vacio) {
        if (!els.productosDropdown) return;
        const opciones = productos
            .sort((a, b) => Number(b.codigoExacto) - Number(a.codigoExacto) || normalize(a.nombre).localeCompare(normalize(b.nombre)))
            .map(producto => {
                const stock = calcularEstadoStock(producto);
                const detalle = [producto.codigo || `ID ${producto.id}`, [producto.marca, producto.submarca].filter(Boolean).join(' '), producto.categoria]
                    .filter(Boolean).join(' · ');
                const boton = opcionDeLista(`
                    <span><strong>${esc(producto.nombre)}</strong>
                        <span class="cotz-nota">${esc(detalle)}</span>
                        ${producto.caracteristicasResumen ? `<span class="cotz-nota">${esc(producto.caracteristicasResumen)}</span>` : ''}
                        ${stock.etiqueta ? `<span class="badge-erp ${stock.estado === 'sin-stock' ? 'badge-erp-danger' : 'badge-erp-warning'}">${esc(stock.etiqueta)}</span>` : ''}</span>
                    <span class="total-display">${formatCurrency(producto.precioVenta)}</span>`, () => {
                    agregarProducto(producto, 1);
                    // En una pantalla táctil volver al buscador abriría otra vez el teclado.
                    if (!window.matchMedia?.('(pointer: coarse)').matches) els.productoBuscar?.focus();
                });
                boton.dataset.estadoStock = stock.estado;
                return boton;
            });
        abrirLista(els.productoBuscar, els.productosDropdown, opciones, vacio || 'No encontramos productos con ese texto.');
    }

    // Aviso periódico "actualizar datos del cliente": el servidor decide (configuración global);
    // el modal vive en Venta/Create (_ActualizarDatosClienteModal). Accesorio: nunca bloquea.
    async function avisarActualizacionDatosCliente(cliente) {
        if (!cliente?.id || !window.ClienteActualizarDatos) return;
        try {
            const resp = await fetch('/api/ventas/EstadoActualizacionDatosCliente?clienteId=' + encodeURIComponent(cliente.id),
                { headers: { Accept: 'application/json' } });
            if (!resp.ok) return;
            const estado = await resp.json();
            if (!estado.requiereActualizacion || state.clienteSeleccionado?.id !== cliente.id) return;
            window.ClienteActualizarDatos.mostrar({
                id: cliente.id,
                nombre: `${cliente.nombre || ''} ${cliente.apellido || ''}`.trim() || cliente.display || '',
                dias: estado.diasSinActualizar || 0,
                nuevaPestana: true,
                ignorarPospuesto: true
            });
        } catch { /* aviso accesorio */ }
    }

    /* ---------------------------------------------------------------------
       Cliente
    --------------------------------------------------------------------- */
    function nombreCompleto(cliente) {
        return cliente.apellido && cliente.nombre
            ? `${cliente.apellido}, ${cliente.nombre}`
            : (cliente.display || cliente.apellido || cliente.nombre || '');
    }

    // El cliente cambia el resultado (crédito personal), así que elegirlo o sacarlo vuelve a calcular.
    function setCliente(cliente) {
        state.clienteSeleccionado = cliente;
        [els.clienteBuscar, els.nombreLibre, els.dniLibre, els.telefonoLibre].forEach(quitarError);
        if (els.clienteId) els.clienteId.value = cliente?.id || '';
        if (els.clienteBuscar) els.clienteBuscar.value = '';
        cerrarLista(els.clienteBuscar, els.clientesDropdown);
        // Los datos de entrega eran del cliente anterior: pasan a ser los del nuevo.
        completarEnvioConCliente({ reemplazar: true });
        invalidarSimulacion();
        avisarActualizacionDatosCliente(cliente);

        if (cliente) {
            texto(els.clienteNombre, nombreCompleto(cliente));
            texto(els.clienteDoc, documentoCliente(cliente));
        }
        mostrarSi(els.clienteSeleccionado, cliente);
        mostrarSi(els.limpiarCliente, cliente);
        mostrarSi(els.clienteBuscador, !cliente);
        mostrarSi(els.contactoLibre, !cliente);
        evaluarAptitudCredito();
        // El control que se tocó dejó de estar: el foco sigue en su reemplazo.
        const conFoco = document.activeElement;
        if (conFoco === document.body || conFoco?.offsetParent === null) (cliente ? els.limpiarCliente : els.clienteBuscar)?.focus({ preventScroll: true });
    }

    async function buscarClientes() {
        const term = els.clienteBuscar?.value?.trim() || '';
        if (term.length < 2) {
            cerrarLista(els.clienteBuscar, els.clientesDropdown);
            return;
        }

        try {
            const data = await fetchJson(`${urls.clientes}?term=${encodeURIComponent(term)}&take=10`);
            renderDropdownClientes(data || []);
        } catch {
            renderDropdownClientes([], 'No se pudieron buscar clientes.');
        }
    }

    function renderDropdownClientes(clientes, vacio) {
        if (!els.clientesDropdown) return;
        const opciones = clientes.map(cliente => opcionDeLista(`
                <span><strong>${esc(nombreCompleto(cliente) || 'Cliente')}</strong>
                    <span class="cotz-nota">${esc(documentoCliente(cliente))}</span></span>`,
            () => setCliente(cliente)));
        abrirLista(els.clienteBuscar, els.clientesDropdown, opciones, vacio || 'No encontramos clientes con ese texto.');
    }

    function buildRequest() {
        const descPct = parseNonNegativeDecimal(els.descuentoGralPct?.value);
        const descImporte = parseNonNegativeDecimal(els.descuentoGralImporte?.value);

        const anticipo = parseNonNegativeDecimal(els.anticipo?.value);

        const request = {
            clienteId: state.clienteSeleccionado?.id || null,
            nombreClienteLibre: els.nombreLibre?.value?.trim() || null,
            descuentoGeneralPorcentaje: descPct !== null && descPct > 0 ? descPct : null,
            descuentoGeneralImporte: descImporte !== null && descImporte > 0 ? descImporte : null,
            // Solo Credito personal lo consume (saldo = total - anticipo, antes del recargo).
            // El servidor vuelve a validar 0 <= anticipo <= total: nunca se calcula acá.
            anticipo: anticipo !== null ? anticipo : 0,
            productos: state.productos.map(p => ({
                productoId: p.productoId,
                cantidad: p.cantidad,
                descuentoPorcentaje: (p.descuentoPorcentaje !== null && p.descuentoPorcentaje > 0) ? p.descuentoPorcentaje : null,
                descuentoImporte: (p.descuentoImporte !== null && p.descuentoImporte > 0) ? p.descuentoImporte : null,
                tipoArmado: p.tipoArmado || null,
                entregaCajaCerrada: !!p.entregaCajaCerrada,
                productoUnidadId: p.productoUnidadId || null
            })),
            // Envío Ciudad/Rural: el importe sale de la tabla global en el servidor, no de acá.
            tipoEnvio: hayEnvioGuardado() ? parseInt(els.envioTipo.value, 10) : null,
            // Fase 4.9: moneda del presupuesto (0 = pesos, 1 = dólares). El servidor calcula con la cotización vigente.
            monedaComercial: monedaPresupuesto()
        };

        $$('[data-cotizacion-medio]').forEach(input => {
            request[input.dataset.cotizacionMedio] = input.checked;
        });

        return request;
    }

    // B-9: `configurar` ({ texto, url }) llega solo si falta configurar algo (el dólar de hoy) y el usuario puede arreglarlo;
    // configurar-faltante.js valida la dirección y le suma la vuelta a esta pantalla. Lo usan el cálculo, el guardado y el paso a venta.
    function accionesConfigurar(configurar) {
        const enlace = window.TheBury?.enlaceConfigurar?.(configurar);
        return enlace ? [{ texto: enlace.textContent, href: enlace.getAttribute('href') }] : [];
    }

    function mostrarErroresDeCalculo(data) {
        showFeedback((data.errores || []).join(' ') || 'No se pudo calcular con estos datos. Revisalos.', 'error',
            accionesConfigurar(data.configurar));
    }

    async function simular() {
        clearTimeout(autoSimularTimer);
        clearFeedback();
        if (!puedeCalcular()) return;

        const seq = state.simSeq;
        state.errorCalculo = false;
        setBusy(true);
        try {
            const data = await fetchJson(urls.simular, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]')?.value || ''
                },
                body: JSON.stringify(buildRequest())
            });
            // Algo cambió mientras se calculaba: ese cambio ya programó otro cálculo.
            if (seq !== state.simSeq) return;
            state.ultimaSimulacion = data;
            state.opcionSeleccionada = null;
            renderResultado(data);
            evaluarAptitudCredito();
            if (data.exitoso === false) {
                mostrarSinResultados('Todavía no se pudo calcular.');
                mostrarErroresDeCalculo(data);
            }
        } catch (error) {
            if (seq !== state.simSeq) return;
            state.errorCalculo = true;
            // Los importes anteriores ya no valen.
            hide(els.resultados);
            showFeedback(esErrorTecnico(error) ? 'No se pudo calcular el total. Revisá la conexión.' : error.message, 'error',
                [{ texto: 'Volver a intentar', alPulsar: () => simular() }]);
        } finally {
            setBusy(false);
            if (seq === state.simSeq) {
                els.totalesBar?.removeAttribute('aria-busy');
                els.resultados?.removeAttribute('aria-busy');
                renderSeleccionBar();
            }
        }
    }

    // Sin red el mensaje es del navegador («Failed to fetch») y sin cuerpo JSON es «HTTP 500»: ninguno sirve para seguir.
    function esErrorTecnico(error) {
        return !error.message || error instanceof TypeError || /^HTTP \d+$/.test(error.message);
    }

    /* ---------------------------------------------------------------------
       Entrega: los datos del envío se completan en la página y viajan al crear la venta (VentaEnvio); la cotización sólo guarda el tipo
    --------------------------------------------------------------------- */
    function precioCorto(n) { return formatCurrency(n).replace(/,00$/, ''); }

    function poblarTiposEnvio() {
        if (!els.envioTipo) return;
        enviosDisponibles.forEach(e => els.envioTipo.add(new Option(`${e.nombre} · ${precioCorto(e.precio)}`, String(e.tipo))));
        if (enviosDisponibles.length === 1) els.envioTipo.value = String(enviosDisponibles[0].tipo);
    }

    // Completa los datos de entrega con los del cliente. Sin «reemplazar» no pisa lo que ya se escribió.
    function completarEnvioConCliente({ reemplazar = false } = {}) {
        const c = state.clienteSeleccionado;
        [
            [els.envioDestinatario, c && nombreCompleto(c)],
            [els.envioDomicilio, c?.domicilio],
            [els.envioTelefono, c?.telefono],
            [els.envioLocalidad, c?.localidad],
            [els.envioProvincia, c?.provincia],
            [els.envioCp, c?.codigoPostal]
        ].forEach(([campo, valor]) => {
            if (!campo || (!reemplazar && campo.value.trim())) return;
            // La provincia es una lista oficial: una guardada que no está en la lista se agrega como opción.
            if (campo.tagName === 'SELECT') window.TheBury?.asegurarOpcion?.(campo, valor || '');
            campo.value = valor || '';
            if (campo.value) quitarError(campo);
        });
    }

    function alCambiarEntrega() {
        const conEnvio = els.tieneEnvio.checked;
        mostrarSi(els.envio, conEnvio);
        if (conEnvio) completarEnvioConCliente();
        else [els.envioTipo, els.envioDestinatario, els.envioDomicilio].forEach(quitarError);
        // Sin el tipo todavía no hay nada nuevo que calcular.
        if (els.envioTipo?.value) invalidarSimulacion();
    }

    function datosDeEnvio() {
        const valor = (campo) => campo?.value.trim() || null;
        return hayEnvioGuardado() ? {
            envioDestinatario: valor(els.envioDestinatario),
            envioDomicilio: valor(els.envioDomicilio),
            envioTelefono: valor(els.envioTelefono),
            envioLocalidad: valor(els.envioLocalidad),
            envioProvincia: valor(els.envioProvincia),
            envioCodigoPostal: valor(els.envioCp),
            envioTransportista: valor(els.envioTransportista),
            envioFechaProgramada: els.envioFecha?.value || null,
            envioObservaciones: valor(els.envioObservaciones)
        } : {};
    }

    // «Más opciones» cerrado dice qué tiene cargado.
    function renderResumenCondiciones() {
        const numero = (campo) => parseNonNegativeDecimal(campo?.value) || 0;
        const partes = [];
        const pctGral = numero(els.descuentoGralPct), importeGral = numero(els.descuentoGralImporte);
        if (pctGral > 0) partes.push(`Descuento ${pct(pctGral)}`);
        if (importeGral > 0) partes.push(`Descuento ${precioCorto(importeGral)}`);
        if (numero(els.anticipo) > 0) partes.push(`Anticipo ${precioCorto(numero(els.anticipo))}`);
        if (els.fechaVencimiento?.value) partes.push(`Vence el ${els.fechaVencimiento.value.split('-').reverse().join('/')}`);
        if (els.observaciones?.value.trim()) partes.push('Con notas');
        texto(els.condicionesResumen, partes.join(' · '));
        mostrarSi(els.descuentosAmbos, pctGral > 0 && importeGral > 0);
    }

    /* ---------------------------------------------------------------------
       Facturar al cobrar: tildar abre los datos de la factura (mismo parcial que Venta/Details). El IVA lo calcula el servidor con la
       cotización guardada (/conversion/factura-preview) y la factura se emite recién al cobrar.
    --------------------------------------------------------------------- */
    function renderResumenFacturar() {
        mostrarSi(els.facturarResumen, state.facturarConfig);
        if (!state.facturarConfig) return;
        const { tipo, puntoVenta } = state.facturarConfig;
        texto(els.facturarResumenTexto, `Factura ${tipo}${puntoVenta ? ` · Punto de venta ${puntoVenta}` : ''}`);
    }

    function renderPreviewFactura(preview) {
        texto(els.facturaSubtotal, formatCurrency(preview.subtotal));
        texto(els.facturaIva, formatCurrency(preview.iva));
        texto(els.facturaTotal, formatCurrency(preview.total));
        // Armados y envío integran el total del comprobante: no hay un cobro aparte que explicar.
        hide(els.facturaResumenComercial);
        const alicuotas = preview.resumenAlicuotas || [];
        mostrarSi(els.facturaAlicuotasSection, alicuotas.length > 0);
        els.facturaAlicuotasTbody?.replaceChildren(...alicuotas.map(item => {
            const tr = document.createElement('tr');
            tr.innerHTML = `
                <td class="py-2 pr-3">${esc(item.alicuotaIVANombre)} (${esc(pct(Number(item.porcentajeIVA)))})</td>
                <td class="px-2 py-2 text-right">${formatCurrency(item.baseImponible)}</td>
                <td class="px-2 py-2 text-right">${formatCurrency(item.iva)}</td>
                <td class="py-2 pl-3 text-right">${formatCurrency(item.total)}</td>`;
            return tr;
        }));
    }

    async function abrirModalFacturar() {
        const listo = await listoPara({}) && (state.cotizacionGuardadaId || await guardarParaContinuar());
        if (!listo) {
            if (els.facturarCheckbox) els.facturarCheckbox.checked = !!state.facturarConfig;
            return;
        }

        if (els.facturaTipo) els.facturaTipo.value = state.facturarConfig?.tipo || 'B';
        if (els.facturaPuntoVenta) els.facturaPuntoVenta.value = state.facturarConfig?.puntoVenta || '';
        if (els.facturaFecha) els.facturaFecha.value = state.facturarConfig?.fechaEmision || hoyComercialIso();

        if (!state.facturaPreview || state.facturaPreviewCotizacionId !== state.cotizacionGuardadaId) {
            try {
                state.facturaPreview = await fetchJson(`${urls.convertirBase}/${state.cotizacionGuardadaId}/conversion/factura-preview`);
                state.facturaPreviewCotizacionId = state.cotizacionGuardadaId;
            } catch (error) {
                state.facturaPreview = null;
                showFeedback(esErrorTecnico(error) ? 'No se pudo calcular el IVA de la factura.' : error.message, 'error');
            }
        }
        if (state.facturaPreview) renderPreviewFactura(state.facturaPreview);
        // Mientras guardaba, la casilla perdió el foco si se la tocó con el teclado: el diálogo lo devuelve ahí.
        devolverFoco(els.facturarCheckbox);
        window.openModal?.('modal-facturar-config');
    }

    function guardarModalFacturar() {
        state.facturarConfig = {
            tipo: els.facturaTipo?.value || 'B',
            puntoVenta: els.facturaPuntoVenta?.value.trim() || null,
            fechaEmision: els.facturaFecha?.value || hoyComercialIso()
        };
        if (els.facturarCheckbox) els.facturarCheckbox.checked = true;
        renderResumenFacturar();
        window.closeModal?.('modal-facturar-config');
        renderSeleccionBar();
    }

    // Sin datos elegidos antes, cancelar destilda la casilla; con datos, sólo descarta el cambio en curso.
    function cancelarModalFacturar() {
        window.closeModal?.('modal-facturar-config');
        if (!state.facturarConfig && els.facturarCheckbox) els.facturarCheckbox.checked = false;
    }

    /* ---------------------------------------------------------------------
       Lo que impide cobrar: lo informa el servidor antes de crear la venta (o, si algo cambió en el medio, después)
    --------------------------------------------------------------------- */
    const TEXTOS_BLOQUEO = {
        presupuesto_usd: 'Una venta en dólares se cobra al completarla.',
        credito_personal_requiere_wizard: 'El crédito personal se completa en la venta: plan, primera cuota y contrato.',
        sin_caja: 'No tenés una caja abierta. Abrila para poder cobrar.',
        sin_permiso_confirmar: 'No tenés permiso para cobrar. Dejá la venta lista para la caja.'
    };
    const ACCIONES_BLOQUEO = {
        sin_caja: { texto: 'Abrir caja', alPulsar: () => window.open(urls.caja, '_blank', 'noopener') },
        sin_permiso_confirmar: { texto: 'Completar después', alPulsar: () => completarDespues() },
        presupuesto_usd: { texto: 'Completar después', alPulsar: () => completarDespues() },
        credito_personal_requiere_wizard: { texto: 'Completar después', alPulsar: () => completarDespues() }
    };

    // items: [{ mensaje, acciones: [{ texto, href | alPulsar }] }]
    function pintarBloqueos(titulo, items) {
        texto(els.bloqueosTitulo, titulo);
        els.bloqueosLista?.replaceChildren(...items.map(({ mensaje, acciones }) => {
            const li = document.createElement('li');
            const span = document.createElement('span');
            span.textContent = mensaje;
            li.append(span, ...acciones.map(a => {
                const el = document.createElement(a.href ? 'a' : 'button');
                el.className = 'btn-erp-secondary btn-erp-sm';
                el.textContent = a.texto;
                if (a.href) el.href = a.href;
                else {
                    el.type = 'button';
                    el.addEventListener('click', a.alPulsar);
                }
                return el;
            }));
            return li;
        }));
        mostrarSi(els.bloqueos, items.length > 0);
        if (items.length > 0) els.bloqueos?.focus({ preventScroll: true });
    }

    function renderBloqueos(bloqueos) {
        // Quien no puede cobrar no necesita abrir una caja.
        const sinPermiso = (bloqueos || []).some(b => b.codigo === 'sin_permiso_confirmar');
        pintarBloqueos('Todavía no se puede cobrar', (bloqueos || []).filter(b => !(sinPermiso && b.codigo === 'sin_caja')).map(b => ({
            mensaje: TEXTOS_BLOQUEO[b.codigo] || b.mensaje,
            acciones: ACCIONES_BLOQUEO[b.codigo] ? [ACCIONES_BLOQUEO[b.codigo]] : []
        })));
    }

    /* ---------------------------------------------------------------------
       Guardar la cotización
    --------------------------------------------------------------------- */
    // Una sola fuente para lo que se guarda y para la huella que dice si lo guardado sigue siendo lo que se ve (H-13).
    function construirPayloadGuardado() {
        const payload = {
            simulacion: buildRequest(),
            opcionSeleccionada: state.opcionSeleccionada,
            observaciones: els.observaciones?.value?.trim() || null,
            nombreClienteLibre: els.nombreLibre?.value?.trim() || null,
            telefonoClienteLibre: els.telefonoLibre?.value?.trim() || null,
            dniClienteLibre: els.dniLibre?.value?.trim() || null,
            tipoDocumentoClienteLibre: els.dniLibre?.value?.trim() ? tipoDocumentoLibre().codigo : null,
            fechaVencimiento: els.fechaVencimiento?.value || null,
            // El tipo de envío viaja dentro de simulacion (tipoEnvio); el importe lo fija el servidor.
            tieneEnvio: hayEnvioGuardado(),
            // Fase 4.9: en dólares, la cotización con la que se mostraron los importes (si cambió, el servidor no guarda y se recalcula).
            cotizacionPactoMostradaId: monedaPresupuesto() === 1 ? (state.ultimaSimulacion?.moneda?.cotizacionId ?? null) : null
        };
        // Con una excepción pedida se guarda ese plan como elegido, para que la conversión lo intente. El motivo y el permiso viajan
        // aparte, al convertir: guardar nunca autoriza nada.
        if (!payload.opcionSeleccionada && state.excepcion) {
            payload.opcionSeleccionada = {
                medioPago: state.excepcion.medioPago,
                plan: state.excepcion.plan,
                cantidadCuotas: state.excepcion.cantidadCuotas
            };
        }
        return payload;
    }

    async function guardarCotizacion({ reemplazaCotizacionId = null } = {}) {
        clearFeedback();
        // Con un importe sin aclarar no se guarda, venga de donde venga.
        if (!state.ultimaSimulacion?.exitoso || window.reclamarMontosSinCorregir?.(root)) return null;

        setBusy(true);
        let data;
        let huellaEnviada = null;
        try {
            const payload = construirPayloadGuardado();
            huellaEnviada = JSON.stringify(payload);
            // Lo que hay en pantalla: en modo dolarizado el servidor no guarda si ese total ya cambió.
            payload.totalMostrado = state.ultimaSimulacion.totalBase;
            // R-D2: la del intento anterior queda reemplazada en el mismo guardado (fuera de la huella: no es contenido).
            if (reemplazaCotizacionId) payload.reemplazaCotizacionId = reemplazaCotizacionId;

            data = await fetchJson(urls.guardar, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]')?.value || ''
                },
                body: JSON.stringify(payload)
            });
        } catch (error) {
            setBusy(false);
            if (error.preciosCambiaron) {
                // El dólar cambió mientras se preparaba: se vuelve a calcular para que se vean los importes nuevos.
                await simular();
                // Las tarjetas guardan el precio de cuando se buscó el producto: se actualiza con lo recién calculado.
                (state.ultimaSimulacion?.productos || []).forEach((vigente) => {
                    state.productos
                        .filter((p) => p.productoId === vigente.productoId)
                        .forEach((p) => { p.precioUnitario = Number(vigente.precioUnitario); });
                });
                renderProductos();
                showFeedback(error.message, 'warning');
                return null;
            }
            if (esErrorTecnico(error)) showFeedback('No se pudo guardar. Revisá la conexión y volvé a intentar.', 'error');
            else showFeedback(error.message, 'error', accionesConfigurar(error.configurar));
            return null;
        }

        state.cotizacionGuardadaId = data.id;
        state.huellaUltimoGuardado = huellaEnviada;
        state.cotizacionGuardadaClienteId = state.clienteSeleccionado?.id || null;
        setBusy(false);
        return data;
    }

    // ¿La última cotización guardada sigue siendo exactamente lo que hay en pantalla?
    function intentoVigente() {
        const previa = state.intentoGuardado;
        return !!previa
            && state.cotizacionGuardadaId === previa.data.id
            && previa.huella === JSON.stringify(construirPayloadGuardado());
    }

    // Todos los caminos guardan por acá. Un reintento sin cambios reutiliza la cotización guardada; si algo cambió se guarda otra y la
    // del intento anterior queda reemplazada en el servidor (nunca se borra), salvo que ya sea venta o la haya guardado el operador con
    // «Guardar cotización» (aPedido).
    async function guardarParaContinuar({ aPedido = false } = {}) {
        const previa = state.intentoGuardado;
        if (intentoVigente()) {
            previa.aPedido = previa.aPedido || aPedido;
            return previa.data;
        }
        const reemplaza = previa && !previa.convertida && !previa.aPedido ? previa.data.id : null;
        const data = await guardarCotizacion({ reemplazaCotizacionId: reemplaza });
        if (!data) return null;
        state.intentoGuardado = { data, huella: state.huellaUltimoGuardado, convertida: false, aPedido };
        return data;
    }

    async function guardarSolo() {
        if (!await listoPara({})) return;
        const data = await guardarParaContinuar({ aPedido: true });
        if (!data) return;
        showFeedback(`Cotización ${data.numero} guardada.`, 'ok', [
            ...(data.detalleUrl ? [{ id: 'cotizacion-ver-guardada', texto: 'Ver cotización', href: data.detalleUrl }] : []),
            { id: 'cotizacion-nueva', texto: 'Empezar otra', alPulsar: () => window.location.reload() }
        ]);
        devolverFoco(els.guardar);
    }

    /* ---------------------------------------------------------------------
       Pasar a venta
    --------------------------------------------------------------------- */
    // Cada camino agrega si confirma y si factura.
    function construirPayloadConversion(overrides) {
        return {
            usarPrecioCotizado: true,
            confirmarAdvertencias: true,
            clienteIdOverride: null,
            observacionesAdicionales: null,
            aplicarExcepcionDocumental: !!state.excepcion,
            motivoExcepcionDocumental: state.excepcion?.motivo || null,
            confirmarVenta: false,
            facturar: false,
            tipoFactura: state.facturarConfig?.tipo || 'B',
            ...datosDeEnvio(),
            // Fase 4.9: presupuesto en dólares cuya cotización cambió: solo después de que el servidor mostró la vigente.
            cotizacionPactoMostradaId: state.cotizacionPactoReconfirmada || null,
            ...overrides
        };
    }

    async function postConversion(path, overrides) {
        const resp = await fetch(`${urls.convertirBase}/${state.cotizacionGuardadaId}/conversion/${path}`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]')?.value || ''
            },
            body: JSON.stringify(construirPayloadConversion(overrides))
        });
        const data = await resp.json().catch(() => ({}));
        // Ya es una venta: otro intento sin cambios la reutiliza y el servidor rechaza convertirla dos veces.
        if (path === 'convertir' && resp.ok && data?.exitoso && data?.ventaId
            && state.intentoGuardado?.data.id === state.cotizacionGuardadaId) {
            state.intentoGuardado.convertida = true;
        }
        // Fase 4.9: la cotización del dólar cambió desde el presupuesto en dólares. El próximo intento convierte con la vigente que
        // informó el servidor (reconfirmación explícita del operador).
        if (data?.cotizacionDolarCambio && data.cotizacionVigenteId) {
            state.cotizacionPactoReconfirmada = data.cotizacionVigenteId;
            data.errores = [...(data.errores || []), 'Para convertir con la cotización vigente, volvé a intentarlo.'];
        }
        return { resp, data };
    }

    // Chequeo de sólo lectura con las mismas reglas que confirmar la venta (stock, caja, permisos). No crea nada.
    async function ejecutarPreflight() {
        const { resp, data } = await postConversion('preflight', { facturar: !!state.facturarConfig });
        if (!resp.ok) return null;
        return data;
    }

    const renglon = (rotulo, valor, clase = '') => `<div${clase && ` class="${clase}"`}><dt>${esc(rotulo)}</dt><dd>${esc(valor)}</dd></div>`;

    function abrirModalConfirmarVenta() {
        const row = state.seleccionRow;
        if (!row?.plan) return;
        const c = state.clienteSeleccionado;
        const factura = state.facturarConfig;

        if (els.confirmarResumen) {
            els.confirmarResumen.innerHTML =
                (c ? renglon('Cliente', nombreCompleto(c))
                    : renglon('Cliente', els.nombreLibre?.value.trim() || '—')
                        + renglon(tipoDocumentoLibre().abrev, els.dniLibre?.value.trim() || '—')
                        + renglon('Teléfono', els.telefonoLibre?.value.trim() || '—')) +
                renglon('Forma de pago', `${nombreParaResumen(row)} · ${cuotasConValorTexto(row.plan)}`) +
                renglon('Entrega', hayEnvioGuardado() ? `Envío a domicilio: ${els.envioDomicilio?.value.trim()}` : 'Retira en el local') +
                renglon('Factura', factura ? `Factura ${factura.tipo}${factura.puntoVenta ? ` · Punto de venta ${factura.puntoVenta}` : ''}` : 'Sin factura') +
                renglon('Total a cobrar', formatCurrency(row.plan.total), 'cotz-renglon-total');
        }
        texto(els.confirmarAceptarLabel, factura ? 'Cobrar y facturar' : 'Confirmar y cobrar');
        // Fase 4.8: moneda de cobro (pesos o dólares billete), solo para efectivo en un pago.
        window.MonedaCobro?.configurar(monedaCobroRoot(), {
            total: Number(row.plan.total),
            esEfectivo: esEfectivoMedio(row.opcion.medioPago) && Number(row.plan.cantidadCuotas || 1) <= 1
        });
        window.openModal?.('modal-confirmar-venta');
    }

    function monedaCobroRoot() {
        return document.querySelector('#modal-confirmar-venta [data-moneda-cobro]');
    }

    function esEfectivoMedio(medio) {
        return medio === 0 || medio === '0' || medio === 'Efectivo';
    }

    // «Cobrar ahora»: pide lo que falta, guarda, verifica que se pueda cobrar y recién entonces abre el resumen.
    async function cobrarAhora() {
        if (state.verificando || state.confirmando || state.completando) return;
        if (monedaPresupuesto() === 1 && !esFlujoCreditoPersonal()) return completarDespues();
        const credito = esFlujoCreditoPersonal();
        if (!await listoPara({ cliente: credito ? 'registrado' : 'contacto', envioCompleto: true, formaDePago: true })) return;
        // El crédito personal tiene su propio cierre: primera cuota, contrato y confirmación.
        if (esFlujoCreditoPersonal()) {
            if (!credito && reclamarFaltantes({ cliente: 'registrado' })) return;
            abrirModalCreditoPersonal();
            return;
        }

        state.verificando = true;
        actualizarBotones();
        let bloqueos = null;
        try {
            if (!await guardarParaContinuar()) return;
            const preflight = await ejecutarPreflight();
            if (!preflight) {
                showFeedback('No se pudo verificar la venta. Volvé a intentar.', 'error');
                return;
            }
            if (preflight.listo) abrirModalConfirmarVenta();
            else bloqueos = preflight.bloqueos;
        } catch {
            showFeedback('No se pudo verificar la venta. Revisá la conexión.', 'error');
        } finally {
            state.verificando = false;
            renderSeleccionBar();
            if (bloqueos) renderBloqueos(bloqueos);
            devolverFoco(els.continuar);
        }
    }

    // Aceptar el resumen: crea la venta, la confirma y, si se pidió, la factura. La marca se fija antes del primer await: un segundo
    // clic en el mismo instante no llega a la red.
    async function continuarConOpcion() {
        if (state.confirmando) return;
        state.confirmando = true;
        actualizarBotones();
        try {
            if (!await guardarParaContinuar()) return;
            showFeedback('Registrando el cobro…', 'info');
            await pasarAVenta();
        } finally {
            state.confirmando = false;
            renderSeleccionBar();
            devolverFoco(els.continuar);
        }
    }

    // Se llama después de una verificación sin bloqueos. Si igual no se pudo confirmar o facturar (por ejemplo, se cerró la caja en el
    // medio), la venta ya existe: se explica y se ofrecen sus enlaces, sin navegar solo.
    async function pasarAVenta() {
        if (!state.cotizacionGuardadaId) return;
        try {
            // Fase 4.9 (D49): un presupuesto en dólares se convierte sin confirmar; el cobro y la factura se eligen en la venta.
            const enDolares = monedaPresupuesto() === 1;
            const { resp, data } = await postConversion('convertir', enDolares
                ? { confirmarVenta: false, facturar: false }
                : {
                    confirmarVenta: true,
                    facturar: !!state.facturarConfig,
                    // Fase 4.8: null = cobro en pesos.
                    cobroDolares: state.cobroDolares || null
                });

            if (enDolares && resp.ok && data.exitoso && data.ventaId) {
                showFeedback(`Venta ${data.numeroVenta || ''} creada. Falta cobrarla. Abriendo…`, 'ok');
                window.location.assign(`${urls.ventaEdit}${data.ventaId}`);
                return;
            }

            if (!resp.ok || !data.exitoso || !data.ventaId) {
                showFeedback(erroresDeConversion(data, 'No se pudo crear la venta.'), 'error', accionesConfigurar(data.configurar));
                return;
            }

            const verVenta = { texto: 'Ver venta', href: `${urls.ventaDetails}${data.ventaId}` };
            if (!data.ventaConfirmada) {
                clearFeedback();
                pintarBloqueos('La venta quedó guardada, pero sin cobrar', [{
                    mensaje: data.mensajeConfirmacion || 'No se pudo cobrar. Podés terminarla desde la venta.',
                    acciones: [{ texto: 'Completar venta', href: `${urls.ventaEdit}${data.ventaId}` }, verVenta]
                }]);
                return;
            }

            // Cobrar y facturar son dos operaciones: la venta pudo quedar cobrada y sin factura.
            if (state.facturarConfig && !data.facturada) {
                clearFeedback();
                pintarBloqueos('La venta se cobró, pero falta la factura', [{
                    mensaje: data.mensajeConfirmacion || 'No se pudo emitir la factura.',
                    acciones: [{ texto: 'Facturar', href: `${urls.ventaFacturar}${data.ventaId}` }, verVenta]
                }]);
                return;
            }

            showFeedback(`Venta ${data.numeroVenta || ''} ${data.facturada ? 'cobrada y facturada' : 'cobrada'}. Abriendo…`, 'ok');
            window.location.assign(verVenta.href);
        } catch (error) {
            showFeedback(esErrorTecnico(error)
                ? 'No pudimos saber si la venta se registró. Revisá la lista de ventas antes de volver a intentar.' : error.message, 'error');
        }
    }

    function erroresDeConversion(data, porDefecto) {
        return data.errores?.length ? data.errores.join(' ') : (data.error || porDefecto);
    }

    // «Completar después»: guarda, crea la venta sin confirmar y la abre en el paso del pago. Necesita un cliente registrado.
    async function completarDespues() {
        if (state.completando || state.confirmando || state.verificando) return;
        if (!await listoPara({ cliente: 'registrado', formaDePago: true })) return;
        state.completando = true;
        actualizarBotones();
        try {
            const data = await guardarParaContinuar();
            if (!data) return;
            showFeedback('Guardando la venta…', 'info');

            const { resp, data: conversion } = await postConversion('convertir', {
                confirmarVenta: false,
                facturar: false
            });
            if (!resp.ok || !conversion.exitoso || !conversion.ventaId) {
                showFeedback(erroresDeConversion(conversion, 'No se pudo guardar la venta.'), 'error', accionesConfigurar(conversion.configurar));
                return;
            }
            window.location.assign(`${urls.ventaEdit}${conversion.ventaId}?paso=pago`);
        } catch (error) {
            showFeedback(esErrorTecnico(error)
                ? 'No pudimos saber si la venta se guardó. Revisá la lista de ventas antes de volver a intentar.' : error.message, 'error');
        } finally {
            state.completando = false;
            renderSeleccionBar();
            devolverFoco(els.completar);
        }
    }

    /* ---------------------------------------------------------------------
       Crédito personal: primera cuota → contrato → confirmar la venta, con los mismos endpoints que el paso Crédito
       (Credito/ConfigurarVenta, ContratoVentaCredito/Generar, Venta/Confirmar); no calcula nada
    --------------------------------------------------------------------- */
    const credito = { ventaId: null, creditoId: null, numero: null, contratoUrl: null };

    function esFlujoCreditoPersonal() {
        const row = state.seleccionRow;
        if (row?.plan) return esCreditoPersonalMedio(row.opcion.medioPago);
        return !!state.excepcion;
    }

    function creditoEls() {
        return {
            fecha: $('#cotizacion-credito-fecha'),
            resumen: $('#cotizacion-credito-resumen'),
            error: $('#cotizacion-credito-error'),
            contratoWrap: $('#cotizacion-credito-contrato-wrap'),
            contratoLink: $('#cotizacion-credito-ver-contrato'),
            generar: $('#cotizacion-credito-generar'),
            confirmar: $('#cotizacion-credito-confirmar'),
            cancelar: $('#cotizacion-credito-cancelar'),
            subtitulo: $('#cotizacion-credito-subtitulo'),
            verVenta: $('#cotizacion-credito-ver-venta')
        };
    }

    // configurar (B-9, opcional): «Configurar…» que mandó el servidor junto al rechazo; va a continuación del mensaje.
    function creditoMostrarError(mensaje, configurar) {
        const e = creditoEls().error;
        if (!e) return;
        if (configurar && window.TheBury?.mostrarConConfigurar) window.TheBury.mostrarConConfigurar(e, mensaje, configurar);
        else e.textContent = mensaje || '';
        e.classList.toggle('hidden', !mensaje);
    }

    // Día comercial argentino (fecha-defaults.js), no el del reloj del navegador: con la PC en UTC la fecha de emisión que se
    // proponía ya era la de mañana desde las 21:00.
    function hoyComercialIso() {
        const c = window.TheBury && typeof window.TheBury.ahoraComercial === 'function' ? window.TheBury.ahoraComercial() : null;
        if (c) return c.fecha;
        const d = new Date();
        const p = n => String(n).padStart(2, '0');
        return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`;
    }

    function abrirModalCreditoPersonal() {
        const plan = state.seleccionRow?.plan;
        const cuotas = Number(plan ? plan.cantidadCuotas : state.excepcion?.cantidadCuotas);
        const els2 = creditoEls();
        els2.resumen.innerHTML =
            renglon('Cliente', nombreCompleto(state.clienteSeleccionado)) +
            renglon('Forma de pago', `Crédito personal · ${plan ? cuotasConValorTexto(plan) : `${cuotas} ${cuotas === 1 ? 'cuota' : 'cuotas'}`}`) +
            (plan ? renglon('Total financiado', formatCurrency(plan.totalFinanciado ?? plan.total)) : '') +
            (state.excepcion ? renglon('Excepción', 'Se autoriza al confirmar') : '');

        const yaGenerado = !!credito.contratoUrl;
        if (els2.fecha) {
            // La que propone el servidor (un mes); se puede cambiar.
            if (!els2.fecha.value) els2.fecha.value = els2.fecha.defaultValue;
            els2.fecha.disabled = yaGenerado;
        }
        mostrarSi(els2.generar, !yaGenerado);
        mostrarSi(els2.confirmar, yaGenerado && puedeConfirmarCredito);
        mostrarSi(els2.verVenta, yaGenerado && !puedeConfirmarCredito);
        if (els2.verVenta && credito.ventaId) els2.verVenta.href = `${urls.ventaDetails}${credito.ventaId}`;
        mostrarSi(els2.contratoWrap, yaGenerado);
        if (yaGenerado) {
            els2.contratoLink.href = credito.contratoUrl;
            els2.contratoLink.textContent = 'Ver o imprimir el contrato';
        }
        texto(els2.subtitulo, !yaGenerado ? 'Elegí cuándo vence la primera cuota y generá el contrato.'
            : puedeConfirmarCredito ? 'El contrato está listo. Revisalo y confirmá la venta.'
                : 'El contrato está listo. La venta la confirma el cajero.');
        creditoMostrarError('');
        window.openModal?.('modal-confirmar-credito');
    }

    // La venta existe y espera autorización: el crédito se arma después, desde la venta.
    function mostrarVentaPendienteDeAutorizacion(ventaId) {
        creditoMostrarError('La venta quedó guardada, pero necesita autorización antes de armar el crédito. Seguí desde la venta.');
        const { contratoLink, contratoWrap } = creditoEls();
        contratoLink.href = `${urls.ventaEdit}${ventaId}`;
        contratoLink.textContent = 'Abrir la venta';
        show(contratoWrap);
    }

    // Crea la venta (una sola vez por cotización) y devuelve el crédito pendiente.
    async function asegurarVentaCredito() {
        if (credito.ventaId && credito.creditoId) return true;
        // Cierre residual (R1): la venta de este intento ya existe y espera autorización. Mientras no cambie nada de lo
        // cotizado, «Generar» otra vez no crea otra: se vuelve a indicar la venta.
        if (credito.ventaId && state.intentoGuardado?.convertida && intentoVigente()) {
            mostrarVentaPendienteDeAutorizacion(credito.ventaId);
            return false;
        }
        const data = await guardarParaContinuar();
        if (!data) return false;
        const { resp, data: conv } = await postConversion('convertir', { confirmarVenta: false, facturar: false });
        if (!resp.ok || !conv.exitoso || !conv.ventaId) {
            creditoMostrarError((conv.errores && conv.errores.length) ? conv.errores.join(' ') : (conv.error || 'No se pudo crear la venta.'), conv.configurar);
            return false;
        }
        credito.ventaId = conv.ventaId;
        credito.numero = conv.numeroVenta || null;
        if (!conv.creditoId) {
            mostrarVentaPendienteDeAutorizacion(conv.ventaId);
            return false;
        }
        credito.creditoId = conv.creditoId;
        return true;
    }

    // Guarda el plan (cuotas/anticipo que ya trae el crédito pendiente) con la fecha elegida.
    async function configurarCreditoConFecha(fecha) {
        const params0 = new URLSearchParams({ id: String(credito.creditoId), ventaId: String(credito.ventaId), embedded: 'true' });
        const r0 = await fetch(`/Credito/ConfigurarVenta?${params0}`);
        if (!r0.ok) {
            const d = await r0.json().catch(() => null);
            creditoMostrarError(d?.message || 'No se pudo cargar la configuración del crédito.');
            return false;
        }
        const doc = new DOMParser().parseFromString(await r0.text(), 'text/html');
        const campos = ['CreditoId', 'VentaId', 'ClienteId', 'Monto', 'MontoFinanciado', 'FuenteConfiguracion',
            'MetodoCalculo', 'PerfilCreditoSeleccionadoId', 'CantidadCuotas', 'Anticipo', 'TasaMensual',
            'GastosAdministrativos', 'MedioPagoPrimeraCuota'];
        const params = new URLSearchParams();
        campos.forEach(n => {
            const el = doc.querySelector(`[name="${n}"]`);
            if (el) params.append(n, el.value ?? '');
        });
        params.append('FechaPrimeraCuota', fecha);
        params.append('CobrarPrimeraCuota', doc.querySelector('[data-primera-cuota-cobrar]')?.checked ? 'true' : 'false');
        const token = doc.querySelector('input[name="__RequestVerificationToken"]')?.value;
        if (token) params.append('__RequestVerificationToken', token);
        params.append('embedded', 'true');

        const resp = await fetch('/Credito/ConfigurarVenta', {
            method: 'POST',
            headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
            body: params.toString()
        });
        const data = await resp.json().catch(() => null);
        if (!resp.ok || !data?.success) {
            creditoMostrarError(data?.message || (data?.errors && Object.values(data.errors).flat().join(' ')) || 'No se pudo configurar el crédito. Revisá los valores.');
            return false;
        }
        return true;
    }

    async function generarContratoCredito() {
        const els2 = creditoEls();
        const fecha = els2.fecha?.value;
        if (!fecha) {
            creditoMostrarError('Elegí la fecha de la primera cuota.');
            els2.fecha?.focus();
            return;
        }
        // La pestaña del contrato se reserva en el mismo gesto del click (si no, el navegador la bloquea).
        let ventana = null;
        try { ventana = window.open('about:blank', '_blank'); if (ventana) ventana.opener = null; } catch { ventana = null; }
        els2.generar.disabled = true;
        if (els2.cancelar) els2.cancelar.disabled = true;
        creditoMostrarError('');
        let completarDatosCliente = false;
        let clienteIdFaltante = null;
        try {
            if (!await asegurarVentaCredito()) return;
            if (!await configurarCreditoConFecha(fecha)) return;

            const params = new URLSearchParams({ ventaId: String(credito.ventaId) });
            const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
            if (token) params.append('__RequestVerificationToken', token);
            const resp = await fetch('/ContratoVentaCredito/Generar', {
                method: 'POST',
                headers: { 'Content-Type': 'application/x-www-form-urlencoded', 'X-Requested-With': 'XMLHttpRequest' },
                body: params.toString()
            });
            const data = await resp.json().catch(() => null);
            if (!resp.ok || !data?.success || !data.verUrl) {
                creditoMostrarError(data?.message || 'No se pudo generar el contrato.');
                completarDatosCliente = data?.faltaDatosCliente === true;
                clienteIdFaltante = data?.clienteId || null;
                return;
            }
            credito.contratoUrl = data.verUrl;
            try { if (ventana && !ventana.closed) { ventana.location.href = data.verUrl; ventana = null; } } catch { /* queda el link manual */ }
            abrirModalCreditoPersonal();
        } catch (error) {
            creditoMostrarError(esErrorTecnico(error) ? 'No se pudo continuar con el crédito. Revisá la conexión e intentá nuevamente.' : error.message);
        } finally {
            els2.generar.disabled = false;
            if (els2.cancelar) els2.cancelar.disabled = false;
            try { if (ventana && !ventana.closed) ventana.close(); } catch { /* nada */ }

            // Faltan datos del cliente: modal editable (cliente-datos-contractuales.js) y, si se guardaron,
            // se reintenta. Va en el finally porque los `return` de arriba se salen antes de llegar acá.
            const clienteId = clienteIdFaltante || state.cotizacionGuardadaClienteId;
            if (completarDatosCliente && clienteId && window.ClienteDatosContractuales) {
                if (await window.ClienteDatosContractuales.abrir(clienteId)) {
                    creditoMostrarError('');
                    generarContratoCredito();
                }
            }
        }
    }

    // Venta/Confirmar es un POST MVC clásico (redirige a Details): se envía como formulario.
    function confirmarVentaCredito() {
        if (!credito.ventaId || !credito.contratoUrl) return;
        creditoEls().confirmar.disabled = true;
        const form = document.createElement('form');
        form.method = 'post';
        form.action = `/Venta/Confirmar/${credito.ventaId}`;
        const add = (name, value) => {
            const i = document.createElement('input');
            i.type = 'hidden'; i.name = name; i.value = value;
            form.appendChild(i);
        };
        add('__RequestVerificationToken', document.querySelector('input[name="__RequestVerificationToken"]')?.value || '');
        add('aplicarExcepcionDocumental', state.excepcion ? 'true' : 'false');
        add('motivoExcepcionDocumental', state.excepcion?.motivo || '');
        document.body.appendChild(form);
        form.submit();
    }

    /* ---------------------------------------------------------------------
       Resultados (rtable: grupos por medio, expandibles por plan)
    --------------------------------------------------------------------- */
    function flattenOpciones(opciones) {
        const rows = [];
        opciones.forEach(opcion => {
            if (opcion.planes && opcion.planes.length) {
                opcion.planes.forEach(plan => rows.push({ opcion, plan }));
            } else {
                rows.push({ opcion, plan: null });
            }
        });
        return rows;
    }

    function optionKey(row) {
        return `${row.opcion.medioPago}|${row.plan?.plan || ''}|${row.plan?.cantidadCuotas || ''}`;
    }

    function toSeleccion(row) {
        if (!row.plan) return null;
        return {
            medioPago: row.opcion.medioPago,
            plan: row.plan.plan || null,
            cantidadCuotas: row.plan.cantidadCuotas || null
        };
    }

    function estadoLabel(estado) {
        if (typeof estado === 'string') return estado;
        return {
            0: 'Disponible',
            1: 'NoDisponible',
            2: 'RequiereCliente',
            3: 'RequiereEvaluacion',
            4: 'BloqueadoPorProducto',
            5: 'PlanInactivo',
            6: 'CuotaInactiva',
            7: 'AnticipoInvalido'
        }[estado] || 'NoDisponible';
    }

    const MEDIO_LABELS = {
        0: 'Efectivo',
        1: 'Transferencia',
        2: 'Tarjeta crédito',
        3: 'Tarjeta débito',
        4: 'MercadoPago',
        5: 'Crédito personal'
    };

    // `nombre` viene de la configuración y suele estar en minúscula y sin tildes ("tarjeta credito"): si sólo difiere del canónico en
    // eso, se usa el canónico; cualquier otro nombre configurado se respeta.
    function medioLabel(medio, nombre) {
        const canonico = typeof medio === 'string' ? medio : MEDIO_LABELS[medio];
        if (nombre) return canonico && normalize(nombre) === normalize(canonico) ? canonico : nombre;
        if (typeof medio === 'string') return medio;
        return canonico || 'Medio';
    }

    const NOMBRE_VISIBLE = { 'Tarjeta crédito': 'Tarjeta de crédito', 'Tarjeta débito': 'Tarjeta de débito', 'MercadoPago': 'Mercado Pago' };

    function nombreMedio(opcion) {
        const label = medioLabel(opcion.medioPago, opcion.nombreMedioPago);
        return NOMBRE_VISIBLE[label] || label;
    }

    // Lo que el plan agrega al nombre del medio (la tarjeta, un plan propio): sin repetir el medio ni las cuotas, que van en su columna.
    function nombrePlan(row) {
        const medio = normalize(medioLabel(row.opcion.medioPago, row.opcion.nombreMedioPago));
        return (row.plan?.plan || '').split(' · ').map(p => p.trim())
            .filter(p => p && normalize(p) !== medio && !/^\d+\s+(cuotas?|pagos?)$/i.test(p))
            .join(' · ');
    }

    function esCreditoPersonalMedio(medio) {
        return medioLabel(medio, null) === 'Crédito personal';
    }

    function esTarjetaMedio(medio) {
        const label = medioLabel(medio, null);
        return label === 'Tarjeta crédito' || label === 'Tarjeta débito';
    }

    /* ---------------------------------------------------------------------
       Excepción documental de crédito personal (VENTA-COTIZACION-EXCEPCION-01). La decide el servidor al crear la venta
       (IVentaService.AplicarExcepcionDocumentalSiCorresponde): documentación incompleta o cupo insuficiente se pueden exceptuar con
       motivo y permiso ventas.authorize; la mora, nunca. Acá sólo se evita ofrecer lo que va a rechazar.
    --------------------------------------------------------------------- */
    function esExcepcionDisponible(aptitud) {
        if (!aptitud) return false;
        if (aptitudTone(aptitud) !== 'no-apto') return false;
        if (aptitud.mora?.tiene) return false;
        const documentacionIncompleta = aptitud.documentacion?.completa === false;
        const cupoInsuficiente = Number(aptitud.faltante || 0) > 0;
        return documentacionIncompleta || cupoInsuficiente;
    }

    // Excepción ya pedida para esta fila, o null.
    function excepcionParaRow(row) {
        return state.excepcion && state.excepcion.key === optionKey(row) ? state.excepcion : null;
    }

    function resetExcepcion() {
        state.excepcion = null;
    }

    // Con la validación de cupo desactivada el cupo no se calculó (llega 0): es «sin validar», no «$0».
    function cupoTexto(data) {
        return data && data.cupoEvaluado === false ? 'Sin validar' : formatCurrency(data.cupoDisponible);
    }

    // D-02: el backend (IClienteAptitudService) decide si las referencias verificadas alcanzan; acá sólo se muestra
    // «verificadas de requeridas» y el enlace a la sección de referencias del cliente.
    function referenciasFaltan(data) {
        return !!data?.referencias && data.referencias.evaluada === true && data.referencias.cumple === false;
    }

    function referenciasHtml(data) {
        if (!referenciasFaltan(data)) return '';
        const r = data.referencias;
        const url = typeof r.url === 'string' && r.url.startsWith('/') ? r.url : '';
        const enlace = url ? ` <a href="${esc(url)}" class="erp-enlace">Ver referencias del cliente</a>` : '';
        return `<p data-cotizacion-referencias>Referencias verificadas: ${esc(String(r.verificadas))} de ${esc(String(r.requeridas))}. La venta va a necesitar la autorización de otra persona.${enlace}</p>`;
    }

    // Aptitud del cliente tal como la devuelve IClienteAptitudService (sin la validación de venta).
    function aptitudToneCliente(data) {
        if (!data) return null;
        if (data.estado === 'RequiereAutorizacion') return 'requiere-autorizacion';
        return data.apto === true ? 'apto' : 'no-apto';
    }

    // Cierre residual (punto 2): `data.venta` es la validación de venta que la conversión vuelve a correr
    // (IValidacionVentaService, la misma que Venta/Create). Si rechaza o pide autorización, el crédito no se muestra
    // disponible aunque el cliente salga «Apto» (p. ej. con la validación de cupo desactivada y un puntaje sin límite
    // configurado, la conversión igual lo rechaza). Sólo puede restringir: nunca afloja la aptitud del cliente.
    function aptitudTone(data) {
        const tone = aptitudToneCliente(data);
        if (!tone || !data.venta) return tone;
        if (data.venta.noViable === true) return 'no-apto';
        if (data.venta.requiereAutorizacion === true && tone === 'apto') return 'requiere-autorizacion';
        return tone;
    }

    // Motivos (texto del servidor) de la validación de venta cuando es ella, y no la aptitud del cliente, la que restringe.
    function motivosVenta(data) {
        if (!data?.venta || aptitudTone(data) === aptitudToneCliente(data)) return [];
        return Array.isArray(data.venta.motivos) ? data.venta.motivos.filter(Boolean) : [];
    }

    // Motivo por el que el crédito tiene condiciones, para la fila de la tabla. El estado (no apto, requiere autorización) ya se ve al lado.
    function aptitudNota() {
        const data = state.aptitud;
        if (!data || state.aptitudClienteId !== state.clienteSeleccionado?.id) return '';
        const tone = aptitudTone(data);
        if (!tone || (tone === 'apto' && data.excedeCupo !== true)) return '';
        if (data.excedeCupo === true) return `Supera el cupo por ${formatCurrency(data.faltante)}`;
        return motivosVenta(data)[0] || resumenAptitud(data);
    }

    // «Mora 85 días · Faltan 3 documentos»: en una línea, lo que informó el servidor.
    function resumenAptitud(data) {
        const partes = [];
        const dias = Number(data.mora?.dias);
        if (data.mora?.tiene && dias > 0) partes.push(`Mora de ${dias} ${dias === 1 ? 'día' : 'días'}`);
        const faltantes = Array.isArray(data.documentacion?.faltantes) ? data.documentacion.faltantes.length : 0;
        if (faltantes > 0) partes.push(faltantes === 1 ? 'Falta 1 documento' : `Faltan ${faltantes} documentos`);
        if (referenciasFaltan(data)) partes.push(`Referencias verificadas ${data.referencias.verificadas} de ${data.referencias.requeridas}`);
        return partes.join(' · ') || (Array.isArray(data.motivos) && data.motivos.find(Boolean)) || '';
    }

    /* ---------------------------------------------------------------------
       Aptitud para crédito personal del cliente elegido. La evalúa el servidor (/api/cotizacion/aptitud-credito, la misma fuente que
       usan la venta y la ficha del cliente); acá sólo se muestra. La tarjeta nombra el crédito para que no se lea como un veredicto
       sobre toda la venta.
    --------------------------------------------------------------------- */
    function renderAptitudCredito(view) {
        if (!els.aptitudCredito) return;
        mostrarSi(els.aptitudCredito, view);
        els.aptitudCredito.innerHTML = view ? aptitudHtml(view) : '';
    }

    function tarjetaAptitud(tono, titulo, resumen, detalle) {
        return `<div class="aptitud-card aptitud-card--${tono}">
                <p class="aptitud-card__head">Crédito personal: <strong>${titulo}</strong></p>
                ${resumen ? `<p class="aptitud-card__resumen">${resumen}</p>` : ''}
                ${detalle ? `<details class="cotz-plegado aptitud-card__detalle"><summary>Ver por qué</summary><div class="cotz-plegado__cuerpo">${detalle}</div></details>` : ''}
            </div>`;
    }

    function aptitudHtml(view) {
        if (view.tone === 'evaluando') return tarjetaAptitud('evaluando', 'consultando…');
        // Un fallo de la consulta no es un rechazo del cliente.
        if (view.tone === 'error') {
            return tarjetaAptitud('error', 'no se pudo consultar',
                '<button type="button" class="btn-erp-ghost btn-erp-sm" data-cotizacion-reintentar-aptitud>Volver a consultar</button>');
        }

        const data = view.data;
        const tone = aptitudTone(data);
        const excede = data.excedeCupo === true;
        const cupo = renglon('Cupo disponible', cupoTexto(data)) + renglon('Esta venta', formatCurrency(data.montoSolicitado));
        const datos = `<dl class="erp-datos erp-datos--renglones">${cupo}${excede || (tone === 'no-apto' && data.cupoEvaluado !== false)
            ? renglon('Faltante', formatCurrency(data.faltante)) : ''}</dl>`;
        const lista = (motivos) => motivos.length ? `<ul>${motivos.map(m => `<li>${esc(m)}</li>`).join('')}</ul>` : '';
        const motivos = Array.isArray(data.motivos) ? data.motivos.filter(Boolean) : [];

        // «Apto» describe al cliente, no a este monto (H11).
        if (tone === 'apto' && excede) {
            return tarjetaAptitud('no-apto', 'supera el cupo disponible', '',
                `${datos}<p>No se puede financiar este monto: bajalo, elegí otra forma de pago o ampliá el límite del cliente.</p>`);
        }
        if (tone === 'apto') {
            return tarjetaAptitud('apto', 'Apto', data.cupoEvaluado === false ? '' : `Cupo disponible: ${formatCurrency(data.cupoDisponible)}`);
        }

        // La restricción puede ser del cliente o de la validación de venta (motivosVenta), que corre también al convertir.
        const deLaVenta = motivosVenta(data);
        const resumen = esc(deLaVenta[0] || resumenAptitud(data));
        const detalle = `${datos}${lista([...motivos, ...deLaVenta])}${referenciasHtml(data)}`;
        if (tone === 'requiere-autorizacion') {
            return tarjetaAptitud('requiere-autorizacion', 'Requiere autorización', resumen, `<p>${excede
                ? 'Supera el cupo: con este monto la venta no se va a poder confirmar, aunque la autoricen.'
                : 'Podés seguir: un supervisor tiene que autorizar la venta.'}</p>${detalle}`);
        }
        return tarjetaAptitud('no-apto', 'No apto', resumen, detalle);
    }

    // Sólo evalúa con cliente + monto cotizado real (nunca al tipear, nunca sin
    // cliente): dispara al seleccionar/quitar cliente y después de cada simulación
    // exitosa con ese cliente. Cachea por clienteId+monto para no repetir la misma
    // consulta en renders sucesivos que no cambiaron ninguno de los dos.
    async function evaluarAptitudCredito() {
        if (!els.aptitudCredito) return;
        const cliente = state.clienteSeleccionado;
        if (!cliente?.id) {
            // §12 (pedido del usuario, 2026-09-17): bumpear el token también acá — sin esto,
            // una consulta en vuelo para un cliente que se QUITA (no se reemplaza por otro)
            // seguía teniendo token === state.aptitudToken al resolver y pisaba este estado
            // "sin cliente" con datos de un cliente que ya no está seleccionado.
            state.aptitudToken++;
            state.aptitud = null;
            state.aptitudClienteId = null;
            state.aptitudMonto = null;
            renderAptitudCredito(null);
            return;
        }

        const monto = Number(state.ultimaSimulacion?.totalBase ?? previewBase()) || 0;
        if (monto <= 0) {
            // Mismo motivo: si el monto cae a 0 (p.ej. se vació el carrito) mientras una
            // consulta anterior está en vuelo, esa respuesta tardía no debe aplicarse acá.
            state.aptitudToken++;
            renderAptitudCredito(null);
            return;
        }

        if (state.aptitud && state.aptitudClienteId === cliente.id && state.aptitudMonto === monto) {
            renderAptitudCredito({ tone: 'ok', data: state.aptitud });
            return;
        }

        const token = ++state.aptitudToken;
        renderAptitudCredito({ tone: 'evaluando' });
        try {
            const data = await fetchJson(`${urls.aptitudCredito}?clienteId=${cliente.id}&monto=${monto}`);
            if (token !== state.aptitudToken) return; // superado por una consulta más nueva
            state.aptitud = data;
            state.aptitudClienteId = cliente.id;
            state.aptitudMonto = monto;
            renderAptitudCredito({ tone: 'ok', data });
            refrescarTablaPorAptitud();
        } catch {
            if (token !== state.aptitudToken) return;
            state.aptitud = null;
            renderAptitudCredito({ tone: 'error' });
        }
    }

    // La aptitud llega después de pintar la tabla: se repinta para que las dos digan lo mismo.
    function refrescarTablaPorAptitud() {
        if (state.ultimaSimulacion?.exitoso) renderResultado(state.ultimaSimulacion);
    }

    // Recargo del plan en %, o negativo si es un descuento (p. ej. efectivo). costoFinancieroTotal es un importe, no un porcentaje.
    function recargoValor(plan) {
        if (!plan) return 0;
        const descuento = Number(plan.descuentoPorcentaje || 0);
        if (descuento > 0) return -descuento;
        return Math.max(Number(plan.recargoPorcentaje || 0), Number(plan.interesPorcentaje || 0));
    }

    function pct(n) {
        return `${new Intl.NumberFormat('es-AR', { maximumFractionDigits: 2 }).format(n)}%`;
    }

    function groupByMedioPago(rows) {
        const groups = [];
        const seen = new Map();
        rows.forEach(row => {
            const key = row.opcion.medioPago;
            if (!seen.has(key)) {
                const group = { medioPago: key, label: medioLabel(key, row.opcion.nombreMedioPago), opcion: row.opcion, rows: [] };
                seen.set(key, group);
                groups.push(group);
            }
            seen.get(key).rows.push(row);
        });
        return groups;
    }

    // ------------------------------------------------------------------ Fase 4.9: moneda del presupuesto
    function monedaPresupuesto() {
        const opcion = document.querySelector('[data-cotizacion-moneda-opcion]:checked');
        return Number.parseInt(opcion?.value, 10) === 1 ? 1 : 0;
    }

    // En la zona comercial que informa el servidor (la misma del detalle del presupuesto), no en la del navegador.
    const formatoFecha = (() => {
        const zona = document.querySelector('[data-cotizacion-moneda-resumen]')?.dataset.zonaComercial || undefined;
        const formato = { dateStyle: 'short', timeStyle: 'short', hourCycle: 'h23' };
        try { return new Intl.DateTimeFormat('es-AR', { ...formato, timeZone: zona }); }
        catch { return new Intl.DateTimeFormat('es-AR', formato); }
    })();

    // Manda la moneda de la venta y la otra va debajo; en una venta en pesos, «≈» marca el equivalente informativo. Los dos importes los
    // calculó el servidor.
    function importeHtml(pesos, usd) {
        const enUsd = monedaPresupuesto() === 1 && usd != null;
        const otra = usd == null ? '' : `<span class="cotz-nota">${enUsd ? formatCurrency(pesos) : `≈ ${formatUsd(usd)}`}</span>`;
        return `<span class="total-display">${enUsd ? formatUsd(usd) : formatCurrency(pesos)}</span>${otra}`;
    }

    // Total de la línea: el de la búsqueda hasta que el servidor calcula (con su descuento).
    function precioLineaHtml(producto) {
        const cantidad = Number(producto.cantidad);
        const subtotal = producto.subtotal ?? Number(producto.precioUnitario) * cantidad;
        const cadaUno = producto.subtotalUsd != null ? formatUsd(producto.precioUnitarioUsd) : formatCurrency(producto.precioUnitario);
        return `<div class="cart-row__subtotal">${importeHtml(subtotal, producto.subtotalUsd)}</div>
                        ${cantidad > 1 ? `<span class="cotz-nota">${cadaUno} c/u</span>` : ''}`;
    }

    // Las líneas toman lo que calculó el servidor sin volver a dibujarse: no se pierde el foco de la cantidad ni de los descuentos.
    function sincronizarPreciosLineas(productosCalculados) {
        const enUsd = monedaPresupuesto() === 1;
        state.productos.forEach((producto, index) => {
            const calculado = (productosCalculados || []).find((v) => v.productoId === producto.productoId
                && (v.productoUnidadId || null) === (producto.productoUnidadId || null));
            if (!calculado) return;
            producto.precioUnitario = Number(calculado.precioUnitario);
            producto.subtotal = calculado.subtotal != null ? Number(calculado.subtotal) : null;
            producto.precioUnitarioUsd = enUsd ? calculado.precioUnitarioUsd : null;
            producto.subtotalUsd = enUsd ? calculado.subtotalUsd : null;
            const celda = els.productosTbody?.querySelector(`[data-cotizacion-precio-index="${index}"]`);
            if (celda) celda.innerHTML = precioLineaHtml(producto);
        });
    }

    // Cantidad tecleada: se aplica sin volver a dibujar la fila (no se pierde el foco ni lo escrito). Mientras no es una
    // cantidad entera no se muestra ni se calcula ningún importe: sería el de otra cantidad que la que se ve.
    function aplicarCantidad(campo) {
        const producto = state.productos[Number(campo.dataset.cotizacionCantidadIndex)];
        const cantidad = Number(campo.value);
        const entera = Number.isInteger(cantidad) && cantidad > 0;
        if (entera) producto.cantidad = cantidad;
        producto.subtotal = null;
        producto.subtotalUsd = null;
        invalidarSimulacion();

        const fila = campo.closest('.cart-row');
        fila.querySelector('[data-cotizacion-precio-index]').innerHTML = precioLineaHtml(producto);
        const costo = fila.querySelector('.cart-row__armado-costo');
        const armado = costo && armadosDisponibles.find(a => String(a.tipo) === valorArmadoSeleccionado(producto));
        if (armado) costo.textContent = costoArmado(armado, producto.cantidad);
        if (!entera) {
            clearTimeout(autoSimularTimer);
            texto(fila.querySelector('.cart-row__subtotal .total-display'), '—');
            if (armado) costo.textContent = '—';
        }
    }

    // Al pie de las formas de pago: con qué dólar se calcularon los importes en la otra moneda y para qué sirven.
    function renderMonedaPresupuesto(moneda) {
        const destino = document.querySelector('[data-cotizacion-moneda-resumen]');
        if (!destino) return;
        if (moneda?.cotizacion == null) {
            destino.textContent = '';
            return;
        }
        const fecha = moneda.fechaUtc ? `, ${formatoFecha.format(new Date(moneda.fechaUtc))}` : '';
        const dolar = `el dólar a ${formatCurrency(moneda.cotizacion)} (${moneda.fuente || 'oficial comprador'}${fecha})`;
        destino.textContent = monedaPresupuesto() === 1
            ? `Los pesos son los que salen en la factura, con ${dolar}. Los precios en dólares quedan fijos al guardar.`
            : `≈ es cuánto sería en dólares, a modo informativo, con ${dolar}.`;
    }

    document.querySelectorAll('[data-cotizacion-moneda-opcion]').forEach((opcion) => {
        opcion.addEventListener('change', () => {
            state.cotizacionPactoReconfirmada = null;
            renderResumenCondiciones();
            invalidarSimulacion();
        });
    });

    /* ---------------------------------------------------------------------
       Tabla de formas de pago
    --------------------------------------------------------------------- */
    // Un plan de crédito personal «No apto» no se puede elegir ni cuenta como el mejor precio: la venta lo rechaza.
    const bloqueada = r => esCreditoPersonalMedio(r.opcion.medioPago) && aptitudTone(state.aptitud) === 'no-apto';

    function renderResultado(data) {
        if (!data || !els.resultadosTbody) return;
        renderMonedaPresupuesto(data.moneda);
        sincronizarPreciosLineas(data.productos);

        const conFoco = els.resultadosTbody.contains(document.activeElement)
            ? document.activeElement.closest('[data-cotizacion-row-key]')?.dataset.cotizacionRowKey : null;
        const rows = flattenOpciones(data.opcionesPago || []);
        if (!rows.length) {
            els.resultadosTbody.innerHTML = '<tr class="off"><td colspan="4">No hay formas de pago para mostrar.</td></tr>';
        } else {
            let bestKey = null, bestTotal = Infinity;
            rows.forEach(r => {
                if (r.plan && !bloqueada(r) && Number(r.plan.total) < bestTotal) { bestTotal = Number(r.plan.total); bestKey = optionKey(r); }
            });

            // Primero lo disponible, de menor a mayor precio; al final, lo que no se puede usar. El orden propio, si existe, manda.
            const groups = groupByMedioPago(rows)
                .map(group => {
                    const totales = group.rows.filter(r => r.plan).map(r => Number(r.plan.total));
                    return { group, tienePlanes: totales.length > 0, minTotal: totales.length ? Math.min(...totales) : Infinity };
                })
                .sort((a, b) => (a.tienePlanes === b.tienePlanes) ? (a.minTotal - b.minTotal) : (a.tienePlanes ? -1 : 1))
                .map(x => x.group);
            const ordenGuardado = cargarOrdenMedios();
            if (ordenGuardado.length) {
                const pos = g => { const i = ordenGuardado.indexOf(String(g.medioPago)); return i < 0 ? Infinity : i; };
                groups.sort((a, b) => pos(a) - pos(b));
            }
            state.ordenEnTabla = groups.map(g => String(g.medioPago));

            // Se conserva lo que eligió el operador; si no eligió o ya no se ofrece, la recomendada o la más barata. Con una excepción
            // pedida no se elige otra.
            const vigente = state.elegidaKey && rows.find(r => r.plan && optionKey(r) === state.elegidaKey && !bloqueada(r));
            const elegida = state.excepcion ? null : (vigente
                || rows.find(r => r.plan?.recomendado && !bloqueada(r))
                || rows.find(r => r.plan && optionKey(r) === bestKey)
                || null);
            state.seleccionRow = elegida;
            state.opcionSeleccionada = elegida && toSeleccion(elegida);

            const frag = document.createDocumentFragment();
            groups.forEach(group => appendGroup(frag, group, bestKey));
            els.resultadosTbody.replaceChildren(frag);
            updateSelectedRowHighlight(elegida ? optionKey(elegida) : state.excepcion?.key);
        }

        show(els.resultados);
        ordenarFilasDeMedios();
        // El motivo de una forma de pago no disponible ya está en su fila.
        const motivos = (data.opcionesPago || []).map(o => o.motivoNoDisponible);
        const pideCliente = (data.opcionesPago || []).some(o => estadoLabel(o.estado) === 'RequiereCliente');
        texto(els.avisos, (data.advertencias || [])
            .filter(a => !motivos.includes(a) && !(pideCliente && /requiere cliente/i.test(a))).join(' '));
        if (conFoco) els.resultadosTbody.querySelector(`[data-cotizacion-row-key="${CSS.escape(conFoco)}"] .rt-accion button`)?.focus({ preventScroll: true });
        renderSeleccionBar();
    }

    // Único punto de elección: lo usan la fila y el detalle del plan. Elegir descarta una excepción pedida.
    function seleccionarRow(row) {
        if (!row?.plan) return;
        resetExcepcion();
        state.opcionSeleccionada = toSeleccion(row);
        state.seleccionRow = row;
        state.elegidaKey = optionKey(row);
        texto(els.pagosError, '');
        updateSelectedRowHighlight(optionKey(row));
        renderSeleccionBar();
    }

    // La acción acompaña al estado del crédito: «No apto» no ofrece elegir (a lo sumo una excepción, con permiso) y «Requiere
    // autorización» lo dice en el botón.
    function accionCellHtml(row, selectedKey) {
        const key = optionKey(row);
        const boton = (atributo, rotulo, elegida, clase = 'btn-erp-secondary') =>
            `<button type="button" class="${clase} btn-erp-sm" ${atributo}="${esc(key)}" aria-pressed="${elegida}" aria-label="${esc(`${rotulo}: ${nombreParaResumen(row)}, ${planLabelCuotas(row.plan)}`)}">${rotulo}</button>`;
        const tone = esCreditoPersonalMedio(row.opcion.medioPago) ? aptitudTone(state.aptitud) : null;
        if (tone === 'no-apto') {
            if (excepcionParaRow(row)) return boton('data-cotizacion-ver-excepcion', 'Excepción solicitada', true, 'btn-erp-warning');
            return puedeExcepcionDocumental && esExcepcionDisponible(state.aptitud)
                ? boton('data-cotizacion-excepcion', 'Solicitar excepción', false)
                : '<span class="rt-accion-bloqueada">No disponible</span>';
        }
        if (selectedKey && key === selectedKey) return boton('data-cotizacion-elegir', 'Elegida', true, 'btn-erp-secondary rt-elegida');
        return boton('data-cotizacion-elegir', tone === 'requiere-autorizacion' ? 'Solicitar autorización' : 'Elegir', false);
    }

    // Orden propio de las formas de pago: se guarda en este navegador y sólo cambia cómo se listan.
    const ORDEN_MEDIOS_STORAGE_ID = 'cotizacion.ordenMedios.v1';

    function cargarOrdenMedios() {
        try {
            const v = JSON.parse(localStorage.getItem(ORDEN_MEDIOS_STORAGE_ID) || '[]');
            return Array.isArray(v) ? v.map(String) : [];
        } catch { return []; }
    }

    function guardarOrdenMedios(orden) {
        try {
            if (orden && orden.length) localStorage.setItem(ORDEN_MEDIOS_STORAGE_ID, JSON.stringify(orden));
            else localStorage.removeItem(ORDEN_MEDIOS_STORAGE_ID);
        } catch { /* sin almacenamiento: no se persiste */ }
    }

    const filasDeMedios = () => $$('[data-cotizacion-medio-fila]');

    // El guardado o el de la tabla y, detrás, los medios que no figuran.
    function ordenDeMedios() {
        const guardado = cargarOrdenMedios();
        const base = guardado.length ? guardado : state.ordenEnTabla;
        const todos = filasDeMedios().map(f => f.dataset.cotizacionMedioFila);
        return [...base.filter(k => todos.includes(k)), ...todos.filter(k => !base.includes(k))];
    }

    function ordenarFilasDeMedios() {
        const filas = new Map(filasDeMedios().map(f => [f.dataset.cotizacionMedioFila, f]));
        const orden = ordenDeMedios();
        orden.forEach((clave, i) => {
            const fila = filas.get(clave);
            fila.parentElement.append(fila);
            fila.querySelector('[data-cotizacion-medio-mover="-1"]').disabled = i === 0;
            fila.querySelector('[data-cotizacion-medio-mover="1"]').disabled = i === orden.length - 1;
        });
        mostrarSi(els.resultadosOrdenReset, cargarOrdenMedios().length > 0);
    }

    function moverMedio(boton) {
        const fila = boton.closest('[data-cotizacion-medio-fila]');
        const clave = fila.dataset.cotizacionMedioFila;
        const orden = ordenDeMedios();
        const i = orden.indexOf(clave), j = i + Number(boton.dataset.cotizacionMedioMover);
        if (j < 0 || j >= orden.length) return;
        [orden[i], orden[j]] = [orden[j], orden[i]];
        guardarOrdenMedios(orden);
        repintarOrden();
        // En una punta el botón usado se deshabilita: el foco pasa al otro.
        (boton.disabled ? fila.querySelector('[data-cotizacion-medio-mover]:not(:disabled)') : boton)?.focus();
    }

    function repintarOrden() {
        if (state.ultimaSimulacion) renderResultado(state.ultimaSimulacion);
        else ordenarFilasDeMedios();
    }

    function planLabelCuotas(plan) {
        return Number(plan.cantidadCuotas) > 1 ? `${plan.cantidadCuotas} cuotas` : '1 pago';
    }

    // Una forma de pago ocupa una fila: su plan más barato, con «Elegir». Los demás planes quedan detrás de «Ver más planes».
    function appendGroup(frag, group, bestKey) {
        const planes = group.rows.filter(r => r.plan);
        if (!planes.length) {
            const tr = document.createElement('tr');
            tr.className = 'off';
            const motivo = (esCreditoPersonalMedio(group.medioPago) && aptitudNota())
                || group.opcion.motivoNoDisponible
                || (estadoLabel(group.opcion.estado) === 'RequiereCliente' ? 'Elegí un cliente para ver las cuotas.' : 'No tiene planes activos.');
            tr.innerHTML = `<td class="rt-medio">${esc(nombreMedio(group.opcion))}</td><td colspan="3" class="rt-motivo">${esc(motivo)}</td>`;
            frag.appendChild(tr);
            return;
        }

        const principal = planes.reduce((a, b) => Number(b.plan.total) < Number(a.plan.total) ? b : a);
        const resto = planes.filter(r => r !== principal);
        const gkey = `g${group.medioPago}`;
        const elegidaKey = state.seleccionRow ? optionKey(state.seleccionRow) : state.excepcion?.key;
        if (resto.some(r => optionKey(r) === elegidaKey)) state.gruposAbiertos.add(gkey);
        const abierto = state.gruposAbiertos.has(gkey);

        const parent = buildRow(principal, bestKey, resto.length ? { gkey, cantidad: resto.length, abierto } : null);
        parent.classList.add('parent');
        parent.dataset.group = gkey;
        frag.appendChild(parent);
        resto.forEach(row => {
            const detail = buildRow(row, bestKey);
            detail.classList.add('detail');
            detail.dataset.g = gkey;
            detail.hidden = !abierto;
            frag.appendChild(detail);
        });
    }

    function textoVerPlanes({ cantidad, abierto }) {
        return abierto ? 'Ver menos planes' : `Ver ${cantidad} ${cantidad === 1 ? 'plan' : 'planes'} más`;
    }

    function cuotaEnLaOtraMonedaHtml(plan) {
        if (!(Number(plan.cantidadCuotas) > 1) || plan.valorCuotaUsd == null) return '';
        return `<span class="cotz-nota">${monedaPresupuesto() === 1 ? formatCurrency(plan.valorCuota) : `≈ ${formatUsd(plan.valorCuotaUsd)}`}</span>`;
    }

    // masPlanes: { gkey, cantidad, abierto } en una forma de pago con más planes, null si tiene uno solo y sin definir en los
    // planes desplegados.
    function buildRow(row, bestKey, masPlanes) {
        const { plan, opcion } = row;
        const key = optionKey(row);
        const esCredito = esCreditoPersonalMedio(opcion.medioPago);
        const tone = esCredito ? aptitudTone(state.aptitud) : null;
        const ajuste = recargoValor(plan);
        const estado = tone === 'no-apto' ? '<span class="badge-erp badge-erp-danger">No apto</span>'
            : tone === 'requiere-autorizacion' ? '<span class="badge-erp badge-erp-warning">Requiere autorización</span>' : '';
        const mejor = key === bestKey ? '<span class="badge-erp badge-erp-success">Mejor precio</span>' : '';
        // Los planes desplegados van debajo de su forma de pago: alcanza con lo que los distingue.
        const deGrupo = masPlanes === undefined;
        const nombre = (deGrupo && nombrePlan(row)) || nombreMedio(opcion);
        const notas = (deGrupo ? [] : [nombrePlan(row), esCredito && aptitudNota()]).filter(Boolean).map(n => `<span class="cotz-nota plan-nombre">${esc(n)}</span>`).join('');

        const tr = document.createElement('tr');
        tr.dataset.cotizacionRowKey = key;
        tr.dataset.cotizacionOpcionKey = key;
        tr.innerHTML = `
            <td class="rt-medio">${esc(nombre)} ${mejor}${deGrupo ? '' : estado}${notas}</td>
            <td class="rt-cuotas"><span>${esc(cuotasConValorTexto(plan))}</span>${cuotaEnLaOtraMonedaHtml(plan)}
                ${masPlanes ? `<button type="button" class="cotz-enlace" data-cotizacion-ver-planes="${esc(masPlanes.gkey)}" aria-expanded="${masPlanes.abierto}">${textoVerPlanes(masPlanes)}</button>` : ''}
                ${plan.saldoAFinanciar != null ? `<button type="button" class="cotz-enlace" data-cotizacion-ver-plan="${esc(key)}">Ver cuotas</button>` : ''}</td>
            <td class="rt-total erp-tabla__num">${importeHtml(plan.total, plan.totalUsd)}
                ${ajuste ? `<span class="cotz-nota">${ajuste > 0 ? `${pct(ajuste)} de recargo` : `${pct(-ajuste)} de descuento`}</span>` : ''}</td>
            <td class="rt-accion">${accionCellHtml(row, null)}</td>`;
        return tr;
    }

    function alternarPlanes(boton) {
        const gkey = boton.dataset.cotizacionVerPlanes;
        const abierto = boton.getAttribute('aria-expanded') !== 'true';
        state.gruposAbiertos[abierto ? 'add' : 'delete'](gkey);
        boton.setAttribute('aria-expanded', String(abierto));
        const filas = $$(`#cotizacion-resultados-tbody tr.detail[data-g="${CSS.escape(gkey)}"]`);
        filas.forEach(tr => { tr.hidden = !abierto; });
        boton.textContent = textoVerPlanes({ cantidad: filas.length, abierto });
    }

    // Marca la fila elegida y actualiza su botón, sin sacarle el foco.
    function updateSelectedRowHighlight(selectedKey) {
        $$('#cotizacion-resultados-tbody tr[data-cotizacion-row-key]').forEach(tr => {
            const key = tr.dataset.cotizacionRowKey;
            tr.classList.toggle('selected', key === selectedKey);
            const row = findRowByKey(key);
            const celda = tr.querySelector('td.rt-accion');
            if (!row || !celda) return;
            const teniaFoco = celda.contains(document.activeElement);
            celda.innerHTML = accionCellHtml(row, selectedKey);
            if (teniaFoco) celda.querySelector('button')?.focus({ preventScroll: true });
        });
    }

    function findRowByKey(key) {
        const rows = flattenOpciones(state.ultimaSimulacion?.opcionesPago || []);
        return rows.find(r => optionKey(r) === key) || null;
    }

    // «N cuotas de $X» cuando son todas iguales; si alguna difiere (redondeo o cuotas sin recargo, CSR-ML6), la tabla por cuota.
    function formatearVectorCuotas(cuotas) {
        if (!Array.isArray(cuotas) || cuotas.length === 0) return '';
        if (cuotas.length === 1) {
            return `1 cuota de ${formatCurrency(cuotas[0].total)}`;
        }
        const primera = cuotas[0].total;
        const todasIguales = cuotas.every(c => Math.abs(Number(c.total) - Number(primera)) < 0.005);
        return todasIguales
            ? `${cuotas.length} cuotas de ${formatCurrency(primera)}`
            : 'Ver detalle por cuota';
    }

    // Las cuotas sin recargo salen del plan (plan.cuotasSinRecargo), no de interés = 0: con un plan al 0 % todas lo tendrían.
    function formatearCuotasSinRecargo(lista) {
        if (!Array.isArray(lista) || lista.length === 0) return 'Ninguna';
        return lista.slice().sort((a, b) => a - b).join(', ');
    }

    // Tal cual el vector del servidor: no recalcula capital, recargo ni total.
    function renderTablaCuotasCredito(cuotas) {
        els.planCreditoCuotasTablaBody?.replaceChildren(...(Array.isArray(cuotas) ? cuotas : []).map(c => {
            const tr = document.createElement('tr');
            tr.innerHTML = `
                <td>${esc(c.numeroCuota)}</td>
                <td class="erp-tabla__num">${formatCurrency(c.capital)}</td>
                <td class="erp-tabla__num">${Number(c.interes) === 0 ? '<span class="badge-erp badge-erp-neutral">Sin recargo</span>' : formatCurrency(c.interes)}</td>
                <td class="erp-tabla__num">${formatCurrency(c.total)}</td>`;
            return tr;
        }));
    }

    // Detalle del plan de crédito personal, con la misma acción que ofrece su fila.
    function openPlanDrawer(row) {
        if (!row?.plan) return;
        state.planAbiertoKey = optionKey(row);
        const plan = row.plan;
        const ajuste = recargoValor(plan);
        texto(els.planTitulo, [nombreMedio(row.opcion), nombrePlan(row), planLabelCuotas(plan)].filter(Boolean).join(' · '));
        texto(els.planTotal, formatCurrency(plan.total));

        const tone = esCreditoPersonalMedio(row.opcion.medioPago) && state.aptitudClienteId === state.clienteSeleccionado?.id
            ? aptitudTone(state.aptitud) : null;
        const conCondiciones = !!tone && tone !== 'apto';
        mostrarSi(els.planElegibilidad, conCondiciones);
        if (els.planElegibilidad) els.planElegibilidad.innerHTML = conCondiciones ? aptitudHtml({ data: state.aptitud }) : '';

        state.planDrawerMode = tone !== 'no-apto' ? 'elegir'
            : excepcionParaRow(row) ? 'excepcion-vigente'
                : puedeExcepcionDocumental && esExcepcionDisponible(state.aptitud) ? 'excepcion' : 'bloqueado';
        if (els.planElegirDrawer) {
            show(els.planElegirDrawer);
            els.planElegirDrawer.disabled = state.planDrawerMode === 'excepcion-vigente' || state.planDrawerMode === 'bloqueado';
            els.planElegirDrawer.textContent = {
                elegir: tone === 'requiere-autorizacion' ? 'Solicitar autorización' : 'Elegir',
                excepcion: 'Solicitar excepción',
                'excepcion-vigente': 'Excepción solicitada',
                bloqueado: 'No disponible'
            }[state.planDrawerMode];
        }
        renderFormularioExcepcionEnDrawer(row);

        const anticipo = Number(plan.anticipo || 0);
        $$('#modal-plan [data-plan-con-anticipo]').forEach(fila => mostrarSi(fila, anticipo > 0));
        texto(els.planCreditoPrecio, formatCurrency(Number(plan.saldoAFinanciar) + anticipo));
        texto(els.planCreditoAnticipo, formatCurrency(anticipo));
        texto(els.planCreditoSaldo, formatCurrency(plan.saldoAFinanciar));
        texto(els.planRecargoLabel, ajuste < 0 ? 'Descuento' : 'Recargo');
        texto(els.planCreditoImporteRecargo, formatCurrency(Math.abs(Number(plan.costoFinancieroTotal || 0))));
        texto(els.planRecargo, pct(Math.abs(ajuste)));
        texto(els.planCreditoTotalFinanciado, formatCurrency(plan.totalFinanciado));
        // Si alguna cuota difiere no hay un importe que resumir: está en la tabla.
        const vector = formatearVectorCuotas(plan.cuotas);
        texto(els.planCreditoVector, vector);
        mostrarSi(els.planCreditoVector?.parentElement, vector !== 'Ver detalle por cuota');
        texto(els.planCreditoCuotasSinRecargo, formatearCuotasSinRecargo(plan.cuotasSinRecargo));
        mostrarSi(els.planCreditoCuotasSinRecargo?.parentElement, plan.cuotasSinRecargo?.length);
        texto(els.planCreditoFuente, plan.fuentePorcentaje || '—');
        renderTablaCuotasCredito(plan.cuotas);

        window.openModal?.('modal-plan');
    }

    // Formulario de la excepción dentro del detalle: plegado hasta que se toca «Solicitar excepción»; ya pedida, muestra el motivo.
    function renderFormularioExcepcionEnDrawer(row) {
        const vigente = state.planDrawerMode === 'excepcion-vigente';
        mostrarSi(els.planExcepcionPanel, vigente);
        mostrarSi(els.planExcepcionFormulario, !vigente);
        mostrarSi(els.planExcepcionResumenWrap, vigente);
        if (vigente) texto(els.planExcepcionResumen, excepcionParaRow(row)?.motivo || '');
        else limpiarMotivoExcepcion();
    }

    function limpiarMotivoExcepcion() {
        if (!els.planExcepcionMotivo) return;
        els.planExcepcionMotivo.value = '';
        quitarError(els.planExcepcionMotivo);
    }

    function abrirFormularioExcepcionEnDrawer() {
        if (state.planDrawerMode !== 'excepcion') return;
        show(els.planExcepcionPanel);
        // El formulario trae sus botones: el del pie, que lo abrió, sobra mientras se escribe el motivo.
        hide(els.planElegirDrawer);
        els.planExcepcionMotivo?.focus({ preventScroll: true });
        els.planExcepcionFormulario?.scrollIntoView({ block: 'end' });
    }

    function cancelarFormularioExcepcionEnDrawer() {
        hide(els.planExcepcionPanel);
        show(els.planElegirDrawer);
        limpiarMotivoExcepcion();
        els.planElegirDrawer?.focus();
    }

    // Fija el plan para el que se pide la excepción, sin elegirlo: recién el servidor decide, al crear la venta. Reemplaza a la forma
    // elegida antes, que si no se impondría y la venta saldría con otro medio.
    function confirmarExcepcionEnDrawer() {
        const row = findRowByKey(state.planAbiertoKey);
        if (!row) return;
        const motivo = (els.planExcepcionMotivo?.value || '').trim();
        if (!motivo) {
            ponerError(els.planExcepcionMotivo, 'Escribí el motivo.');
            els.planExcepcionMotivo.focus();
            return;
        }
        state.excepcion = {
            key: optionKey(row),
            medioPago: row.opcion.medioPago,
            plan: row.plan.plan,
            cantidadCuotas: row.plan.cantidadCuotas,
            motivo
        };
        state.opcionSeleccionada = null;
        state.seleccionRow = null;
        state.elegidaKey = null;
        window.closeModal?.('modal-plan');
        refrescarTablaPorAptitud();
    }

    /* ---------------------------------------------------------------------
       Eventos
    --------------------------------------------------------------------- */
    /* Teclado de los buscadores (combobox): Enter elige el primer resultado (nunca debe
       disparar el submit implícito del formulario contenedor); flechas recorren las
       opciones; Escape cierra la lista. Las opciones son <button> dentro del listbox. */
    function bindTecladoBuscador(input, dropdown) {
        if (!input || !dropdown) return;
        const opciones = () => [...dropdown.querySelectorAll('button.dropdown-item')];
        const abierto = () => !dropdown.classList.contains('hidden');
        input.addEventListener('keydown', event => {
            if (event.isComposing) return;
            if (event.key === 'Enter') {
                event.preventDefault();
                if (abierto()) opciones()[0]?.click();
            } else if (event.key === 'ArrowDown' && abierto()) {
                event.preventDefault();
                opciones()[0]?.focus();
            } else if (event.key === 'Escape' && abierto()) {
                hide(dropdown);
                input.setAttribute('aria-expanded', 'false');
            }
        });
        dropdown.addEventListener('keydown', event => {
            const lista = opciones();
            const i = lista.indexOf(document.activeElement);
            if (i < 0) return;
            if (event.key === 'ArrowDown') {
                event.preventDefault();
                lista[Math.min(i + 1, lista.length - 1)]?.focus();
            } else if (event.key === 'ArrowUp') {
                event.preventDefault();
                if (i === 0) input.focus(); else lista[i - 1].focus();
            } else if (event.key === 'Escape') {
                event.preventDefault();
                hide(dropdown);
                input.setAttribute('aria-expanded', 'false');
                input.focus();
            }
        });
    }

    function bindEvents() {
        els.productoBuscar?.addEventListener('input', debounce(buscarProductos, 220));
        els.clienteBuscar?.addEventListener('input', debounce(buscarClientes, 220));
        bindTecladoBuscador(els.productoBuscar, els.productosDropdown);
        bindTecladoBuscador(els.clienteBuscar, els.clientesDropdown);

        els.simular?.addEventListener('click', () => simular());
        els.guardar?.addEventListener('click', guardarSolo);
        els.continuar?.addEventListener('click', cobrarAhora);
        els.completar?.addEventListener('click', completarDespues);

        $('#cotizacion-credito-cancelar')?.addEventListener('click', () => window.closeModal?.('modal-confirmar-credito'));
        $('#cotizacion-credito-generar')?.addEventListener('click', generarContratoCredito);
        $('#cotizacion-credito-confirmar')?.addEventListener('click', confirmarVentaCredito);
        els.confirmarAceptar?.addEventListener('click', () => {
            // Fase 4.8: con dólares billete inválidos el modal queda abierto (el bloque muestra el motivo).
            const cobro = window.MonedaCobro?.leer(monedaCobroRoot()) || null;
            if (cobro && cobro.error) {
                monedaCobroRoot()?.querySelector('[data-moneda-cobro-usd]')?.focus();
                return;
            }
            state.cobroDolares = cobro;
            window.closeModal?.('modal-confirmar-venta');
            continuarConOpcion().finally(() => { state.cobroDolares = null; });
        });
        els.confirmarCancelar?.addEventListener('click', () => window.closeModal?.('modal-confirmar-venta'));

        // Los errores se van al corregir; los datos del contacto son parte de lo guardado.
        [els.clienteBuscar, els.productoBuscar, els.envioTipo, els.envioDestinatario, els.envioDomicilio, els.planExcepcionMotivo].forEach(campo => {
            campo?.addEventListener('input', () => quitarError(campo));
        });
        [els.nombreLibre, els.dniLibre, els.telefonoLibre].forEach(campo => {
            campo?.addEventListener('input', () => {
                quitarError(campo);
                quitarError(els.clienteBuscar);
                resetGuardado();
                renderBloqueos([]);
            });
        });
        // Otro tipo de documento cambia la regla del número: el aviso anterior ya no aplica.
        els.tipoDocumentoLibre?.addEventListener('change', () => {
            quitarError(els.dniLibre);
            resetGuardado();
            renderBloqueos([]);
        });

        // Entrega
        poblarTiposEnvio();
        [els.retiraLocal, els.tieneEnvio].forEach(radio => radio?.addEventListener('change', alCambiarEntrega));
        els.envioTipo?.addEventListener('change', () => invalidarSimulacion());

        // Facturar: sólo con permiso ventas.invoice (el servidor lo exige igual).
        if (puedeFacturar) show(els.facturarBloque);
        els.facturarCheckbox?.addEventListener('change', () => {
            if (els.facturarCheckbox.checked) {
                abrirModalFacturar();
            } else {
                state.facturarConfig = null;
                renderResumenFacturar();
                renderSeleccionBar();
            }
        });
        els.facturarEditar?.addEventListener('click', abrirModalFacturar);
        els.facturarGuardar?.addEventListener('click', guardarModalFacturar);
        els.facturarCancelar?.addEventListener('click', cancelarModalFacturar);

        els.limpiarCliente?.addEventListener('click', () => setCliente(null));

        els.aptitudCredito?.addEventListener('click', event => {
            if (!event.target.closest('[data-cotizacion-reintentar-aptitud]')) return;
            state.aptitudClienteId = null; // invalida la cache para forzar una nueva consulta
            evaluarAptitudCredito();
        });

        // Más opciones y formas de pago que se muestran
        $$('[data-cotizacion-medio]').forEach(input => {
            input.addEventListener('change', () => invalidarSimulacion());
        });
        [els.descuentoGralPct, els.descuentoGralImporte, els.anticipo].forEach(el => {
            el?.addEventListener('input', () => { renderResumenCondiciones(); invalidarSimulacion(); });
        });
        [els.fechaVencimiento, els.observaciones].forEach(el => {
            el?.addEventListener('input', () => { renderResumenCondiciones(); resetGuardado(); });
        });

        // Productos: tipo de descuento por línea y quitar
        els.productosTbody?.addEventListener('click', event => {
            // Sólo cambia cuál de los dos campos se ve: el valor cargado en el otro no se pierde.
            const modoBtn = event.target.closest('[data-cotizacion-dto-modo]');
            if (modoBtn) {
                const index = Number(modoBtn.dataset.index);
                const modo = modoBtn.dataset.cotizacionDtoModo === 'importe' ? 'importe' : 'pct';
                if (state.productos[index]) state.productos[index].descModo = modo;
                const control = modoBtn.closest('.dto-control');
                control?.querySelectorAll('[data-cotizacion-dto-modo]').forEach(btn => {
                    btn.setAttribute('aria-pressed', String(btn === modoBtn));
                });
                const pctInput = control?.querySelector('[data-cotizacion-desc-pct-index]');
                const importeInput = control?.querySelector('[data-cotizacion-desc-importe-index]');
                pctInput?.classList.toggle('hidden', modo !== 'pct');
                importeInput?.classList.toggle('hidden', modo !== 'importe');
                (modo === 'pct' ? pctInput : importeInput)?.focus();
                return;
            }

            const deleteButton = event.target.closest('[data-cotizacion-eliminar-index]');
            if (!deleteButton) return;
            const index = Number(deleteButton.dataset.cotizacionEliminarIndex);
            state.pendingDeleteIndex = index;
            texto(els.quitarNombre, state.productos[index]?.nombre || '');
            window.openModal?.('modal-quitar-producto');
        });

        els.quitarConfirm?.addEventListener('click', () => {
            if (state.pendingDeleteIndex !== null && state.pendingDeleteIndex >= 0) {
                state.productos.splice(state.pendingDeleteIndex, 1);
                state.pendingDeleteIndex = null;
                invalidarSimulacion();
                renderProductos();
            }
            window.closeModal?.('modal-quitar-producto');
        });

        // carrito: armado por producto (opcional, por unidad)
        els.productosTbody?.addEventListener('change', event => {
            const armado = event.target.closest('[data-cotizacion-armado-index]');
            if (!armado) return;
            const index = Number(armado.dataset.cotizacionArmadoIndex);
            const producto = state.productos[index];
            if (!producto) return;
            const valor = armado.value;
            producto.entregaCajaCerrada = valor === ARMADO_CAJA_CERRADA;
            producto.tipoArmado = valor && valor !== ARMADO_CAJA_CERRADA ? parseInt(valor, 10) : null;
            invalidarSimulacion();
            renderProductos();
            els.productosTbody?.querySelector(`[data-cotizacion-armado-index="${index}"]`)?.focus();
        });

        // carrito: unidad física por producto (obligatoria si RequiereNumeroSerie; opcional si hay
        // stock trazado mezclado). Elegir una fija la cantidad en 1 (misma regla que Venta/Create).
        els.productosTbody?.addEventListener('change', event => {
            const unidadSelect = event.target.closest('[data-cotizacion-unidad-index]');
            if (!unidadSelect) return;
            const index = Number(unidadSelect.dataset.cotizacionUnidadIndex);
            const producto = state.productos[index];
            if (!producto) return;
            producto.productoUnidadId = unidadSelect.value ? Number(unidadSelect.value) : null;
            if (producto.productoUnidadId) producto.cantidad = 1;
            invalidarSimulacion();
            renderProductos();
            els.productosTbody?.querySelector(`[data-cotizacion-unidad-index="${index}"]`)?.focus();
        });

        // carrito: al salir de la cantidad, lo que no es entero se rechaza con aviso y vuelve la anterior (igual que en Ventas).
        els.productosTbody?.addEventListener('focusin', event => {
            const campo = event.target.closest('[data-cotizacion-cantidad-index]');
            if (campo) campo.cantidadAnterior = state.productos[Number(campo.dataset.cotizacionCantidadIndex)].cantidad;
        });
        els.productosTbody?.addEventListener('change', event => {
            const campo = event.target.closest('[data-cotizacion-cantidad-index]');
            if (!campo) return;
            const producto = state.productos[Number(campo.dataset.cotizacionCantidadIndex)];
            const rechazada = Number(campo.value) !== producto.cantidad; // lo entero ya se aplicó al escribirlo
            if (rechazada) producto.cantidad = campo.cantidadAnterior;
            campo.value = String(producto.cantidad);
            campo.cantidadAnterior = producto.cantidad;
            if (!rechazada) return;
            aplicarCantidad(campo);
            const aviso = document.createElement('p');
            aviso.id = `cotizacion-cantidad-error-${campo.dataset.cotizacionCantidadIndex}`;
            aviso.className = 'erp-campo__error';
            aviso.setAttribute('role', 'alert');
            aviso.textContent = 'Ingresá una cantidad entera mayor que cero.';
            campo.closest('.cart-row__main').after(aviso);
            campo.setAttribute('aria-describedby', aviso.id);
        });

        // carrito: cantidad / descuentos por producto
        els.productosTbody?.addEventListener('input', event => {
            const cantInput = event.target.closest('[data-cotizacion-cantidad-index]');
            if (cantInput) {
                aplicarCantidad(cantInput);
                document.getElementById(cantInput.getAttribute('aria-describedby'))?.remove();
                cantInput.removeAttribute('aria-describedby');
                return;
            }

            const descPctInput = event.target.closest('[data-cotizacion-desc-pct-index]');
            if (descPctInput) {
                const index = Number(descPctInput.dataset.cotizacionDescPctIndex);
                state.productos[index].descuentoPorcentaje = parseNonNegativeDecimal(descPctInput.value);
                marcarDescuentoCargado(descPctInput, 'pct', state.productos[index].descuentoPorcentaje);
                invalidarSimulacion();
                return;
            }

            const descImporteInput = event.target.closest('[data-cotizacion-desc-importe-index]');
            if (descImporteInput) {
                const index = Number(descImporteInput.dataset.cotizacionDescImporteIndex);
                state.productos[index].descuentoImporte = parseNonNegativeDecimal(descImporteInput.value);
                marcarDescuentoCargado(descImporteInput, 'importe', state.productos[index].descuentoImporte);
                invalidarSimulacion();
                return;
            }
        });

        // Formas de pago: elegir, ver más planes, detalle del crédito y excepción
        els.resultadosTbody?.addEventListener('click', event => {
            const boton = event.target.closest('button');
            if (!boton) return;
            const { cotizacionElegir, cotizacionVerPlanes, cotizacionVerPlan, cotizacionExcepcion, cotizacionVerExcepcion } = boton.dataset;
            if (cotizacionVerPlanes) {
                alternarPlanes(boton);
                return;
            }
            const row = findRowByKey(cotizacionElegir || cotizacionVerPlan || cotizacionExcepcion || cotizacionVerExcepcion);
            if (!row) return;
            if (cotizacionElegir) {
                seleccionarRow(row);
                return;
            }
            openPlanDrawer(row);
            if (cotizacionExcepcion) abrirFormularioExcepcionEnDrawer();
        });

        els.medios?.addEventListener('click', event => {
            const boton = event.target.closest('[data-cotizacion-medio-mover]');
            if (boton) moverMedio(boton);
        });
        els.resultadosOrdenReset?.addEventListener('click', () => {
            guardarOrdenMedios([]);
            repintarOrden();
            els.medios?.querySelector('summary')?.focus();
        });

        els.planElegirDrawer?.addEventListener('click', () => {
            if (state.planDrawerMode === 'excepcion') {
                abrirFormularioExcepcionEnDrawer();
                return;
            }
            seleccionarRow(findRowByKey(state.planAbiertoKey));
            window.closeModal?.('modal-plan');
        });
        els.planExcepcionConfirmar?.addEventListener('click', confirmarExcepcionEnDrawer);
        els.planExcepcionCancelar?.addEventListener('click', cancelarFormularioExcepcionEnDrawer);

        document.addEventListener('click', event => {
            if (!event.target.closest('#cotizacion-producto-buscar, #cotizacion-productos-dropdown')) cerrarLista(els.productoBuscar, els.productosDropdown);
            if (!event.target.closest('#cotizacion-cliente-buscar, #cotizacion-clientes-dropdown')) cerrarLista(els.clienteBuscar, els.clientesDropdown);
        });
    }

    bindEvents();
    renderProductos();
    ordenarFilasDeMedios();
    renderResumenCondiciones();
    renderSeleccionBar();
})();
