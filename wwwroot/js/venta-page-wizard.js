/**
 * venta-page-wizard.js
 * Completar o editar una venta en cuatro pasos (_VentaWizardForm.cshtml): qué paso se ve, qué falta en cada uno, el resumen y los
 * avisos sobre los botones. No calcula importes: los copia de lo que devolvió el servidor (venta-create.js, evento venta:totales).
 * Carga antes que venta-create.js: deja lista la semilla window.ventaInicial.
 */
(function () {
    'use strict';

    const root = document.querySelector('[data-venta-pasos]');
    const ventaForm = document.getElementById('venta-form');
    if (!root || !ventaForm) return;

    const semilla = document.getElementById('venta-inicial-json');
    if (semilla?.value && !window.ventaInicial) {
        try {
            window.ventaInicial = JSON.parse(semilla.value);
        } catch {
            window.ventaInicial = null;
        }
    }

    const PASOS = ['productos', 'pago', 'entrega', 'revisar'];
    // Bloques dentro de un paso: se puede pedir el bloque y se abre su paso.
    const BLOQUES = {
        cliente: ['productos', 'step-panel-cliente'],
        credito: ['pago', 'step-panel-credito'],
        envio: ['entrega', 'step-panel-envio'],
        revision: ['revisar', 'step-panel-revision']
    };

    const pagoSelect = document.getElementById('select-tipo-pago');
    const fechaVentaInput = document.getElementById('FechaVenta');
    const tieneEnvio = document.getElementById('chk-tiene-envio');
    const avisoPaso = document.getElementById('wizard-feedback');
    const botonesPaso = Array.from(root.querySelectorAll('[data-step]'));
    const btnVolver = root.querySelector('[data-wizard-back]');
    const btnContinuar = root.querySelector('[data-wizard-next]');
    const btnConfirmar = document.getElementById('btn-confirmar');
    const btnGuardar = document.getElementById('btn-guardar-sin-confirmar');
    const facturarOpcion = document.getElementById('rev-facturar-opcion');
    const chkFacturar = document.getElementById('chk-facturar');
    const campoTipoFactura = document.getElementById('campo-tipo-factura');

    // Solo se confirma si el servidor puso el botón de confirmar (ventas.confirm); si no, la acción es guardar.
    const puedeConfirmar = btnConfirmar?.value === 'confirmar';
    const esEdicion = Boolean(window.ventaInicial?.id);

    let pasoActivo = root.dataset.pasoActivo || PASOS[0];
    let creditoConfigurado = ventaForm.dataset.creditoConfigurado === 'true';
    // La venta tiene un crédito reservado: con otra forma de pago, el servidor lo libera al guardar.
    const creditoReservado = () => ventaForm.dataset.creditoReservado === 'true';
    const esperaAutorizacion = ventaForm.dataset.esperaAutorizacion === 'true';
    const avisoCreditoReservado = document.getElementById('venta-credito-reservado');
    // Las cuotas estaban guardadas y un cambio de productos, cliente o entrega las dejó sin efecto.
    let cuotasSinEfecto = false;
    // Último cálculo del servidor (evento venta:totales): { resultado, detalles }.
    let ultimosTotales = null;

    const visible = (el) => Boolean(el) && !el.closest('.hidden, [hidden]');
    // Lo que está a la vista dentro de su paso, esté abierto o no ese paso.
    const usado = (el) => {
        const paso = el.closest('[data-paso]');
        const oculto = el.closest('.hidden, [hidden]');
        return !oculto || oculto === paso;
    };

    function setText(selector, value) {
        root.querySelectorAll(selector).forEach((node) => {
            if (node.textContent !== value) node.textContent = value;
        });
    }

    function getText(id, fallback) {
        return document.getElementById(id)?.textContent?.trim() || fallback;
    }

    function formatearMoneda(valor) {
        return window.TheBury && typeof window.TheBury.formatCurrency === 'function'
            ? window.TheBury.formatCurrency(valor)
            : `$${Number(valor).toFixed(2)}`;
    }

    // dd/mm/aaaa a partir del valor ISO del campo, sin new Date(): corre el día por zona horaria.
    function formatearFecha(valorIso) {
        const partes = String(valorIso || '').split('-');
        return partes.length === 3 ? `${partes[2]}/${partes[1]}/${partes[0]}` : '';
    }

    function requiereCredito() {
        return typeof window.VentaModule?.requiereCredito === 'function'
            ? window.VentaModule.requiereCredito(pagoSelect)
            : pagoSelect?.value === pagoSelect?.dataset.creditoPersonalValue;
    }

    // ── Avisos ─────────────────────────────────────────────────────────
    function avisar(mensaje) {
        if (!avisoPaso) return;
        avisoPaso.textContent = mensaje;
        avisoPaso.classList.toggle('hidden', !mensaje);
    }

    /** Error junto al campo: queda enlazado con aria-describedby y se va al corregirlo. */
    function marcarCampo(campo, mensaje) {
        limpiarCampo(campo);
        const error = document.createElement('p');
        error.id = `${campo.id || campo.name.replace(/\W/g, '-')}-falta`;
        error.className = 'erp-campo__error venta-falta';
        error.textContent = mensaje;
        campo.insertAdjacentElement('afterend', error);
        campo.setAttribute('aria-invalid', 'true');
        campo.setAttribute('aria-describedby', [campo.getAttribute('aria-describedby'), error.id].filter(Boolean).join(' '));
        campo.dataset.falta = error.id;
    }

    function limpiarCampo(campo) {
        const id = campo.dataset?.falta;
        if (!id) return;
        document.getElementById(id)?.remove();
        campo.removeAttribute('aria-invalid');
        const resto = (campo.getAttribute('aria-describedby') || '').split(' ').filter((d) => d && d !== id).join(' ');
        if (resto) campo.setAttribute('aria-describedby', resto); else campo.removeAttribute('aria-describedby');
        delete campo.dataset.falta;
        if (!root.querySelector('[data-falta]')) avisar('');
    }

    function irAlCampo(campo) {
        if (!campo) return;
        for (let d = campo.closest('details'); d; d = d.parentElement?.closest('details')) d.open = true;
        campo.scrollIntoView({ block: 'center' });
        campo.focus({ preventScroll: true });
    }

    // ── Qué falta en cada paso ─────────────────────────────────────────
    function mensajeDeFormato(campo) {
        const v = campo.validity;
        const limite = (valor) => (campo.type === 'date' ? `el ${formatearFecha(valor)}` : valor);
        if (v.patternMismatch) return campo.dataset.formato || 'Revisá este dato.';
        if (v.rangeUnderflow) return `Tiene que ser ${limite(campo.min)} o ${campo.type === 'date' ? 'después' : 'más'}.`;
        if (v.rangeOverflow) return `Tiene que ser ${limite(campo.max)} o ${campo.type === 'date' ? 'antes' : 'menos'}.`;
        return v.customError ? campo.validationMessage : 'Revisá este dato.';
    }

    /** Campos vacíos u obligatorios mal escritos del paso, con el texto que declara cada uno en data-obligatorio. */
    function camposPendientes(paso) {
        return Array.from(root.querySelectorAll(`[data-paso="${paso}"] :is(input, select, textarea)`))
            // Quedan afuera los campos que no viajan: filtros de búsqueda, producto por agregar, líneas (avisan solas) y cuotas del crédito.
            .filter((c) => usado(c) && c.form === ventaForm && c.type !== 'hidden' && !c.disabled
                && !c.closest('#step-panel-productos, #step-panel-credito'))
            .map((campo) => {
                if (campo.dataset.obligatorio && !campo.value.trim() && !campo.validity.badInput) return { campo, mensaje: campo.dataset.obligatorio };
                return campo.validity.valid ? null : { campo, mensaje: mensajeDeFormato(campo) };
            })
            .filter(Boolean);
    }

    // Texto visible de un botón, sin el nombre de su ícono.
    function textoDelBoton(boton) {
        return Array.from(boton.childNodes)
            .filter((n) => !(n instanceof HTMLElement && n.classList.contains('material-symbols-outlined')))
            .map((n) => n.textContent).join(' ').replace(/\s+/g, ' ').trim();
    }

    function faltaDelCredito() {
        if (!requiereCredito() || creditoConfigurado) return null;
        const bloqueo = document.getElementById('venta-credito-plan');
        if (!document.getElementById('panel-configuracion-credito')) return { mensaje: 'Alguien tiene que autorizar esta venta antes de elegir las cuotas.', campo: bloqueo };
        const motivo = document.getElementById('txt-excepcion-documental');
        if (visible(document.getElementById('excepcion-formulario'))
            && !document.getElementById('panel-excepcion-activa')?.classList.contains('hidden')
            && !document.getElementById('panel-excepcion-crediticia')?.classList.contains('hidden')) {
            return { mensaje: 'Tocá «Aplicar la excepción» o «No aplicarla».', campo: motivo };
        }
        const guardarPlan = document.querySelector('[data-credito-embebido-confirmar]');
        const campo = guardarPlan || document.getElementById('btn-elegir-cuotas');
        if (cuotasSinEfecto) return { mensaje: 'Cambió la venta: volvé a guardar las cuotas del crédito.', campo };
        return { mensaje: guardarPlan ? `Falta guardar las cuotas: tocá «${textoDelBoton(guardarPlan)}».` : 'Falta elegir las cuotas del crédito.', campo };
    }

    const faltantes = {
        productos() {
            const lista = [];
            if (!(parseInt(document.getElementById('hdn-cliente-id')?.value, 10) > 0)) {
                lista.push({ campo: document.getElementById('input-buscar-cliente'), mensaje: 'Elegí el cliente.' });
            }
            const panel = document.getElementById('panel-agregar-producto');
            if (panel && !panel.classList.contains('hidden') && document.getElementById('hdn-producto-id')?.value) {
                lista.push({ campo: document.getElementById('btn-agregar-producto'), mensaje: 'Tocá «Agregar a la venta» o «Descartar».', suelto: true });
            } else if ((document.getElementById('tbody-detalles')?.children.length || 0) === 0) {
                lista.push({ campo: document.getElementById('input-buscar-producto'), mensaje: 'Agregá al menos un producto.' });
            }
            const sinUnidad = root.querySelector('[data-falta-unidad] [data-asignar-unidad]');
            if (sinUnidad) lista.push({ campo: sinUnidad, mensaje: 'Falta elegir la unidad de un producto.', suelto: true });
            // El error ya está junto al campo (venta-create.js, con lo que calculó el servidor).
            const descuento = document.getElementById('txt-descuento-general');
            if (descuento && !descuento.validity.valid) lista.push({ campo: descuento, mensaje: mensajeDeFormato(descuento), suelto: descuento.validity.customError });
            return lista.concat(camposPendientes('productos'));
        },
        pago() {
            const lista = camposPendientes('pago');
            const cheque = document.getElementById('txt-monto-cheque');
            const total = Number(document.getElementById('total-final')?.dataset.valor);
            // Lo exige el servidor al guardar (con un centavo de tolerancia); se avisa antes porque el envío se elige después del cheque.
            if (cheque && usado(cheque) && total > 0 && cheque.value && cheque.validity.valid && Math.abs(Number(cheque.value) - total) > 0.011) {
                lista.push({ campo: cheque, mensaje: `El cheque tiene que ser por el total: ${formatearMoneda(total)}.` });
            }
            const nota = document.getElementById('nota-credito-aviso');
            const panelNota = document.getElementById('panel-nota-credito');
            if (nota?.textContent && panelNota && !panelNota.classList.contains('hidden') && !nota.classList.contains('hidden') && lista.length === 0) {
                lista.push({ campo: document.getElementById('select-nota-credito'), mensaje: nota.textContent, suelto: true });
            }
            // Cobro en dólares billete: moneda-cobro.js ya dice al lado del campo qué falta; sin eso no se puede confirmar.
            const dolares = window.MonedaCobro?.leer?.(root.querySelector('[data-moneda-cobro]'));
            if (dolares?.error) lista.push({ campo: root.querySelector('[data-moneda-cobro-usd]'), mensaje: dolares.error, suelto: true });
            // Venta en dólares con una forma de pago que no la admite: el servidor la rechaza; el motivo está al lado del selector.
            const moneda = root.querySelector('[data-moneda-comercial] [data-moneda-motivo]');
            if (moneda) lista.push({ campo: root.querySelector('[data-moneda-comercial-opcion]:checked'), mensaje: moneda.textContent, suelto: true });
            const credito = faltaDelCredito();
            if (credito) lista.push({ ...credito, suelto: true });
            return lista;
        },
        entrega: () => (tieneEnvio?.checked ? camposPendientes('entrega') : []),
        revisar: () => []
    };

    /** Marca lo que falta en el paso, lo dice sobre los botones y lleva el foco al primero. */
    function mostrarFaltantes(lista) {
        lista.filter((f) => !f.suelto).forEach((f) => marcarCampo(f.campo, f.mensaje));
        avisar(lista.length === 1 ? lista[0].mensaje : `${lista[0].mensaje} Faltan ${lista.length} datos en este paso.`);
        irAlCampo(lista[0].campo);
    }

    /** Primer paso incompleto entre los indicados: lo abre y muestra qué falta. */
    function llevarALoQueFalta(pasos) {
        const paso = pasos.find((p) => faltantes[p]().length > 0);
        if (!paso) return false;
        if (paso !== pasoActivo) setActiveStep(paso);
        mostrarFaltantes(faltantes[paso]());
        return true;
    }

    // ── Pasos ──────────────────────────────────────────────────────────
    function setActiveStep(destino, { inicial = false } = {}) {
        const [paso, bloque] = BLOQUES[destino] || [destino];
        if (!PASOS.includes(paso)) return;
        const cambia = paso !== pasoActivo;

        pasoActivo = paso;
        root.dataset.pasoActivo = paso;
        root.querySelectorAll('[data-paso]').forEach((panel) => { panel.hidden = panel.dataset.paso !== paso; });
        if (cambia) avisar('');
        actualizarBotones();
        refreshStepGating();

        document.dispatchEvent(new CustomEvent('venta:wizard-paso-activo', { detail: { step: paso, inicial } }));

        if (inicial) return;
        const enfocar = bloque && bloque !== 'step-panel-revision' ? document.getElementById(bloque) : null;
        if (enfocar && visible(enfocar)) {
            enfocar.scrollIntoView({ block: 'start' });
            enfocar.focus({ preventScroll: true });
        } else if (cambia) {
            document.getElementById('main-content')?.scrollTo?.({ top: 0 });
            document.getElementById(`paso-${paso}-titulo`)?.focus({ preventScroll: true });
        }
    }

    function actualizarBotones() {
        const enRevisar = pasoActivo === 'revisar';
        if (btnVolver) btnVolver.hidden = pasoActivo === PASOS[0];
        if (btnContinuar) btnContinuar.hidden = enRevisar;
        if (btnConfirmar) btnConfirmar.hidden = !enRevisar;
        if (btnGuardar) btnGuardar.hidden = !enRevisar;
    }

    /** Un paso se puede abrir si ya no falta nada en los anteriores; volver atrás se puede siempre. */
    function refreshStepGating() {
        sincronizarConfirmacion();
        const indiceActivo = PASOS.indexOf(pasoActivo);
        let anterioresCompletos = true;
        PASOS.forEach((paso, i) => {
            const boton = botonesPaso.find((b) => b.dataset.step === paso);
            const completo = faltantes[paso]().length === 0;
            if (boton) {
                const activo = i === indiceActivo;
                const hecho = completo && anterioresCompletos && !activo && paso !== 'revisar';
                boton.disabled = i > indiceActivo && !anterioresCompletos;
                boton.toggleAttribute('data-completo', hecho);
                if (activo) boton.setAttribute('aria-current', 'step'); else boton.removeAttribute('aria-current');
                const estado = boton.querySelector('[data-step-estado]');
                if (estado) estado.textContent = hecho ? ' (listo)' : '';
            }
            anterioresCompletos = anterioresCompletos && completo;
        });
        // Lo que faltaba ya está: el aviso deja de tener sentido. En «Revisar» los avisos son del envío y los borra el próximo intento.
        if (pasoActivo !== 'revisar' && avisoPaso?.textContent && faltantes[pasoActivo]().length === 0) {
            root.querySelectorAll('[data-falta]').forEach(limpiarCampo);
            avisar('');
        }
    }

    // ── Confirmar: qué hace el botón según la forma de pago y la factura ──
    // La casilla viene tildada; si el operador la destilda y pasa por crédito personal (donde no se factura al confirmar), al volver
    // a otra forma de pago sigue destildada.
    let facturarPreferencia = chkFacturar ? chkFacturar.checked : false;

    function sincronizarConfirmacion() {
        const credito = requiereCredito();
        const sueltaCredito = creditoReservado() && !credito;
        if (avisoCreditoReservado && avisoCreditoReservado.classList.contains('hidden') === sueltaCredito) {
            avisoCreditoReservado.textContent = !sueltaCredito ? ''
                : esperaAutorizacion ? 'Al guardar con esta forma de pago se libera el crédito reservado y ya no hace falta la autorización.'
                    : 'Al guardar con esta forma de pago se libera el crédito reservado para esta venta.';
            avisoCreditoReservado.classList.toggle('hidden', !sueltaCredito);
            // La autorización era del crédito: el aviso de que falta se contradice con el de arriba.
            if (esperaAutorizacion) {
                root.querySelectorAll('[data-motivo-sin-cobro], [data-rev-falta-autorizar]').forEach((aviso) => { aviso.hidden = sueltaCredito; });
            }
        }
        if (facturarOpcion) facturarOpcion.classList.toggle('hidden', credito);
        if (chkFacturar && !chkFacturar.disabled) chkFacturar.checked = !credito && facturarPreferencia;
        const factura = Boolean(chkFacturar?.checked) && !credito;
        if (campoTipoFactura) campoTipoFactura.hidden = !factura;
        document.getElementById('rev-facturar-despues')?.classList.toggle('hidden', factura);
        if (!puedeConfirmar || !esEdicion || !btnConfirmar) return;
        btnConfirmar.value = factura ? 'confirmar-facturar' : 'confirmar';
        // Crédito personal (5) y cuenta corriente (7) no cobran en el momento.
        const texto = credito || pagoSelect?.value === '7' ? 'Confirmar venta' : 'Confirmar y cobrar';
        if (btnConfirmar.textContent !== texto) btnConfirmar.textContent = texto;
    }

    chkFacturar?.addEventListener('change', () => {
        if (!chkFacturar.disabled) facturarPreferencia = chkFacturar.checked;
        sincronizarConfirmacion();
    });

    // ── Resumen y revisión ─────────────────────────────────────────────
    function nombreArmado(detalle) {
        let servicios = [];
        try { servicios = JSON.parse(document.getElementById('venta-servicios-json')?.value || '[]'); } catch { /* sin servicios */ }
        return servicios.find((s) => s.tipo === detalle.tipoArmado)?.nombre || 'Armado';
    }

    // Todo importe sale del servidor; las filas sin importe no se muestran.
    function renderDesglose() {
        const r = ultimosTotales?.resultado;
        const detalles = ultimosTotales?.detalles || [];

        const productos = Number(r?.totalProductos) || 0;
        const armados = Number(r?.totalArmados) || 0;
        const envio = Number(r?.importeEnvio) || 0;
        const recargo = (Number(r?.ajustePagoGlobalAplicado) || 0) + (Number(r?.recargoDebitoAplicado) || 0);
        // P-02: el total cobrado se redondea a pesos ANTES del ajuste del medio de pago, así que productos + armados + envío + ajuste
        // puede diferir del total en centavos (o hasta 50 centavos). Se muestra para que el detalle cierre con el total.
        // Débito sin plan global: `total` no incluye el recargo (lo trae `totalConRecargoDebito`); se parte del total que se ve.
        const totalFinal = Number(r?.recargoDebitoAplicado) ? Number(r?.totalConRecargoDebito) : Number(r?.total);
        const redondeoCrudo = Number.isFinite(totalFinal) ? totalFinal - (productos + armados + envio + recargo) : 0;
        const redondeo = Math.abs(redondeoCrudo) >= 0.005 ? Math.round(redondeoCrudo * 100) / 100 : 0;
        const hayDesglose = armados > 0 || envio > 0 || recargo !== 0 || redondeo !== 0;

        const mostrar = (selector, si) => root.querySelectorAll(selector).forEach((nodo) => nodo.classList.toggle('hidden', !si));
        mostrar('[data-rev-desglose]', hayDesglose);
        mostrar('[data-rev-armados-row]', armados > 0);
        mostrar('[data-rev-envio-row]', envio > 0);
        mostrar('[data-rev-recargo-row]', recargo !== 0);
        mostrar('[data-rev-redondeo-row]', redondeo !== 0);
        setText('[data-rev-total-productos]', formatearMoneda(productos));
        setText('[data-rev-armados]', formatearMoneda(armados));
        setText('[data-rev-envio]', formatearMoneda(envio));
        setText('[data-rev-recargo-label]', recargo < 0 ? 'Descuento por forma de pago' : 'Recargo por forma de pago');
        setText('[data-rev-recargo]', formatearMoneda(recargo));
        setText('[data-rev-redondeo]', formatearMoneda(redondeo));
        root.querySelectorAll('[data-rev-armados-lista]').forEach((lista) => {
            lista.replaceChildren(...(r?.detalles || []).flatMap((linea, i) => {
                if (!(Number(linea.armadoSubtotal) > 0)) return [];
                const d = detalles[i];
                const item = document.createElement('li');
                item.textContent = `${d ? nombreArmado(d) : 'Armado'} × ${d?.cantidad ?? ''}${d?.nombre ? ' — ' + d.nombre : ''}: ${formatearMoneda(linea.armadoSubtotal)}`;
                return [item];
            }));
        });

        // Qué suma además de los productos, dicho sin abrir el detalle.
        const incluye = [armados > 0 && 'armado', envio > 0 && 'envío', recargo > 0 && 'recargo por forma de pago', recargo < 0 && 'descuento por forma de pago'].filter(Boolean);
        setText('[data-rev-desglose-resumen]', incluye.length > 0 ? `Incluye ${new Intl.ListFormat('es', { type: 'conjunction' }).format(incluye)}` : '');
    }

    function refreshSummary() {
        const total = getText('total-final', '$0,00');
        const totalProductos = total;
        renderDesglose();

        setText('[data-side-cliente], [data-rev-cliente]', getText('hero-cliente', 'Falta elegirlo'));
        setText('[data-side-pago], [data-rev-pago]', getText('hero-tipo-pago', 'Falta elegirla'));
        setText('[data-side-subtotal], [data-rev-subtotal]', getText('total-subtotal', '$0,00'));
        setText('[data-side-descuento], [data-rev-descuento]', getText('total-descuento', '-$0,00'));
        setText('[data-side-iva], [data-rev-iva]', getText('total-iva', '$0,00'));
        root.querySelector('[data-rev-descuento-row]')?.classList.toggle('hidden', !/[1-9]/.test(getText('total-descuento', '')));
        // El total ya trae envío, armados y el ajuste de la forma de pago: acá solo se copia.
        setText('[data-side-total]', totalProductos);
        setText('[data-rev-total], [data-mobile-total]', total);
        setText('[data-rev-fecha]', formatearFecha(fechaVentaInput?.value));
        refreshEntrega();
        refreshCredito();
        refreshStepGating();
    }

    function refreshEntrega() {
        const conEnvio = Boolean(tieneEnvio?.checked);
        const valor = (id) => document.getElementById(id)?.value?.trim() || '';
        const texto = conEnvio ? 'Envío a domicilio' : 'Retira en el local';
        setText('[data-side-entrega], [data-rev-entrega]', texto);
        setText('[data-rev-entrega-detalle]', conEnvio
            ? [valor('envio-destinatario'), valor('envio-domicilio'), valor('envio-localidad'), formatearFecha(valor('envio-fecha'))].filter(Boolean).join(' · ')
            : '');
    }

    // Condiciones del crédito sin resolver, leídas de lo que ya pintó venta-create.js (no se vuelve a evaluar nada).
    function hayPendientesDeCredito() {
        const abierto = (id) => {
            const el = document.getElementById(id);
            return Boolean(el) && !el.classList.contains('hidden');
        };
        return abierto('panel-documentacion-faltante') || abierto('panel-cupo-insuficiente')
            || (abierto('panel-alerta-mora') && document.getElementById('panel-alerta-mora').dataset.bloqueante === 'true')
            || Boolean(document.querySelector('#lista-motivos [data-bloqueante="true"]'));
    }

    function refreshCredito() {
        const seccion = document.getElementById('revision-credito-personal');
        if (!seccion) return;
        seccion.hidden = !requiereCredito();
        if (seccion.hidden) return;
        const excepcion = document.getElementById('excepcion-confirmada-resumen');
        const aviso = root.querySelector('[data-rev-credito-excepcion]');
        if (aviso) aviso.hidden = !excepcion || excepcion.classList.contains('hidden');
        document.getElementById('rev-credito-pendientes-nota')?.classList.toggle('hidden', !hayPendientesDeCredito());
    }

    function refreshObservaciones() {
        const texto = document.getElementById('Observaciones')?.value.trim() || '';
        setText('[data-rev-observaciones]', texto ? (texto.length > 40 ? `${texto.slice(0, 40)}…` : texto) : 'Sin observaciones');
    }

    // ── Navegación ─────────────────────────────────────────────────────
    botonesPaso.forEach((boton) => boton.addEventListener('click', () => setActiveStep(boton.dataset.step)));
    root.querySelectorAll('[data-ir-paso]').forEach((boton) => boton.addEventListener('click', () => setActiveStep(boton.dataset.irPaso)));

    btnVolver?.addEventListener('click', () => {
        const anterior = PASOS[PASOS.indexOf(pasoActivo) - 1];
        if (anterior) setActiveStep(anterior);
    });

    btnContinuar?.addEventListener('click', () => {
        const indice = PASOS.indexOf(pasoActivo);
        // Se revisan también los pasos anteriores: cambiar la entrega puede haber dejado sin efecto las cuotas del crédito.
        if (llevarALoQueFalta(PASOS.slice(0, indice + 1).reverse()) || !PASOS[indice + 1]) return;
        setActiveStep(PASOS[indice + 1]);
    });

    // Enter en un campo no avanza de paso ni envía: solo los botones hacen cosas.
    ventaForm.addEventListener('keydown', (event) => {
        if (event.key !== 'Enter' || event.isComposing) return;
        if (event.target instanceof HTMLInputElement) event.preventDefault();
    });

    ventaForm.addEventListener('submit', (event) => {
        if (pasoActivo !== 'revisar') {
            event.preventDefault();
            return;
        }
        avisar('');
        if (llevarALoQueFalta(PASOS)) {
            event.preventDefault();
            return;
        }
        // Una venta con crédito se confirma con el contrato generado; lo exige el servidor. Se pide acá, donde se genera.
        if (requiereCredito() && /^confirmar/.test(event.submitter?.value || '')) {
            const pendiente = document.querySelector('#revision-credito-contrato-slot :is([data-credito-embebido-generar-contrato], [data-completar-datos-cliente])');
            if (pendiente && visible(pendiente)) {
                event.preventDefault();
                avisar(pendiente.matches('[data-credito-embebido-generar-contrato]')
                    ? 'Falta generar el contrato.'
                    : 'Faltan datos del cliente para generar el contrato.');
                irAlCampo(pendiente);
            }
        }
    });

    // Corregir un campo borra su aviso; y cualquier cambio puede completar o descompletar un paso.
    ventaForm.addEventListener('input', (event) => {
        limpiarCampo(event.target);
        // Las casillas y opciones avisan con «change», que llega después: recalcular acá pisaría lo que se acaba de tildar.
        if (!event.target.matches('[type="checkbox"], [type="radio"]')) refreshStepGating();
    });
    ventaForm.addEventListener('change', (event) => {
        limpiarCampo(event.target);
        refreshEntrega();
        refreshObservaciones();
        refreshStepGating();
    });
    fechaVentaInput?.addEventListener('change', refreshSummary);
    pagoSelect?.addEventListener('change', () => {
        creditoConfigurado = false;
        cuotasSinEfecto = false;
        avisar('');
        refreshSummary();
    });

    document.addEventListener('venta:cliente-seleccionado', () => {
        const buscador = document.getElementById('input-buscar-cliente');
        if (buscador) limpiarCampo(buscador);
    });
    // Solo los avisos que hablan de «configurado» cambian el estado del plan: la revisión automática del crédito avisa en cada
    // corrida (también al cargar) sin opinar sobre las cuotas.
    document.addEventListener('venta:credito-validado', (event) => {
        if (typeof event.detail?.configurado === 'boolean') {
            cuotasSinEfecto = !event.detail.configurado && !event.detail.origenEmbebido && (creditoConfigurado || cuotasSinEfecto);
            creditoConfigurado = event.detail.configurado;
        }
        refreshCredito();
        refreshStepGating();
    });
    document.addEventListener('venta:envio-toggle', refreshSummary);
    document.addEventListener('venta:totales', (event) => {
        ultimosTotales = event.detail || null;
        refreshSummary();
    });

    const observador = new MutationObserver(refreshSummary);
    ['hero-cliente', 'hero-tipo-pago', 'total-subtotal', 'total-descuento', 'total-iva', 'total-final']
        .map((id) => document.getElementById(id))
        .filter(Boolean)
        .forEach((nodo) => observador.observe(nodo, { childList: true, characterData: true, subtree: true }));

    const observadorCredito = new MutationObserver(refreshCredito);
    ['panel-documentacion-faltante', 'panel-cupo-insuficiente', 'panel-alerta-mora', 'lista-motivos', 'excepcion-confirmada-resumen']
        .map((id) => document.getElementById(id))
        .filter(Boolean)
        .forEach((nodo) => observadorCredito.observe(nodo, { attributes: true, attributeFilter: ['class'], childList: true }));

    // ── Rechazo del servidor: el mensaje va junto a su campo y el aviso de arriba lleva hasta él ──
    function enlazarErroresDelServidor() {
        const banner = document.getElementById('banner-errores');
        if (!banner) return;
        // Datos que viajan ocultos: el mensaje va al control con el que se cargan.
        const cargadosCon = {
            ClienteId: 'input-buscar-cliente',
            Detalles: 'input-buscar-producto',
            'DatosTarjeta.NombreTarjeta': 'select-tarjeta',
            'DatosTarjeta.TipoTarjeta': 'select-tarjeta'
        };
        banner.querySelectorAll('[data-campo]').forEach((item) => {
            const nombre = item.dataset.campo;
            const campo = document.getElementById(cargadosCon[nombre])
                || Array.from(ventaForm.elements).find((c) => c.name === nombre && c.type !== 'hidden');
            if (!campo || !usado(campo)) return;
            const mensaje = item.textContent.trim();
            marcarCampo(campo, mensaje);
            const enlace = document.createElement('button');
            enlace.type = 'button';
            enlace.className = 'erp-enlace';
            enlace.textContent = mensaje;
            enlace.addEventListener('click', () => {
                setActiveStep(campo.closest('[data-paso]')?.dataset.paso || pasoActivo);
                irAlCampo(campo);
            });
            item.replaceChildren(enlace);
        });
        banner.focus();
    }

    // API para venta-create.js y venta-credito-embebido.js.
    window.VentaWizard = Object.assign(window.VentaWizard || {}, {
        setActiveStep, refreshStepGating, avisar, pasoActivo: () => pasoActivo, requiereCredito
    });

    actualizarBotones();
    refreshObservaciones();
    refreshSummary();
    // venta-create.js y venta-credito-embebido.js cargan después: el paso inicial se anuncia cuando ya están escuchando.
    function iniciar() {
        setActiveStep(pasoActivo, { inicial: true });
        enlazarErroresDelServidor();
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', iniciar, { once: true });
    else window.setTimeout(iniciar, 0);
})();
