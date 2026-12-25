/**
 * ordencompra-details.js - ficha de una orden de compra
 *
 * - Auto-dismiss del aviso de éxito; el error (#toast-error) queda a la vista
 * - Confirmación de los cambios de estado (la acción principal, «Marcar en tránsito» y «Cancelar orden») con el diálogo compartido
 * - Imprimir (la hoja A4 la arma ordencompra-module.css con @media print)
 * - Recepción: «Recibir mercadería» abre la columna «Recibo ahora» y su barra; resumen en vivo y confirmación
 */
(() => {
    // autoDismissToasts (shared-ui.js) descarta todos los avisos de la página, incluido el error: con un error a la
    // vista no se llama, para que la persona alcance a leer por qué falló la operación.
    if (!document.getElementById('toast-error')) {
        window.TheBury?.autoDismissToasts?.(4500);
    }

    const printBtn = document.getElementById('btn-imprimir-orden');
    printBtn?.addEventListener('click', () => {
        // Desde «Más»: el menú no va al papel.
        printBtn.closest('[popover]')?.hidePopover?.();
        window.print();
    });

    const ESTADO_CANCELADA = '5'; // EstadoOrdenCompra.Cancelada: la única destructiva (tono rojo)
    let confirmedSubmit = false;

    // Con el envío en vuelo (shared-ui.js, data-prevent-double-submit) no se vuelve a preguntar ni se reenvía.
    const yaEnviando = (target, event) => {
        if (target.dataset.submitting !== '1') return false;
        event.preventDefault();
        return true;
    };

    // La marca dura solo el reenvío (sincrónico): si la validación HTML lo frena, el próximo intento vuelve a preguntar.
    const reenviarConfirmado = (target) => {
        confirmedSubmit = true;
        try {
            target.requestSubmit();
        } finally {
            confirmedSubmit = false;
        }
    };

    // Cambios de estado: cada formulario lleva el estado destino (nuevoEstado) y, desde la vista, el nombre del estado
    // (data-oc-estado), el texto del botón (data-oc-accion) y la consecuencia (data-oc-aviso, OrdenCompraUiHelper.AvisoCambio).
    document.querySelectorAll('#form-cambiar-estado, form[data-oc-estado]').forEach((form) => {
        const campo = form.elements.namedItem('nuevoEstado');
        if (!campo) return;

        form.addEventListener('submit', (e) => {
            if (confirmedSubmit || yaEnviando(form, e)) {
                return;
            }

            e.preventDefault();

            const label = form.dataset.ocEstado || campo.options?.[campo.selectedIndex]?.text?.trim() || '';
            const accion = form.dataset.ocAccion || `Pasar a ${label}`;
            const cancelar = campo.value === ESTADO_CANCELADA;

            // El circuito solo avanza (OrdenCompraTransiciones) y cancelar no revierte lo ya recibido
            // (OrdenCompraService.CambiarEstadoAsync). Sin confirmador no se envía: confirmAction ya cae a confirm() nativo.
            const aviso = form.dataset.ocAviso || (cancelar
                ? 'La orden queda cancelada y no se puede volver atrás. Lo que falta recibir ya no se recibe; lo ya recibido queda en stock.'
                : `La orden pasa a ${label}. Los estados solo avanzan: después no se puede volver al anterior.`);
            window.TheBury.confirmAction(
                aviso,
                () => reenviarConfirmado(form),
                cancelar
                    ? { title: 'Cancelar la orden', confirmLabel: 'Sí, cancelar la orden', cancelLabel: 'No, volver', tone: 'danger' }
                    : { title: accion, confirmLabel: accion, tone: 'primary' }
            );
        });
    });

    initRecepcion();

    /**
     * Recepción de mercadería (solo existe cuando la orden es recepcionable y el usuario puede recibir):
     * «Recibir mercadería» muestra la columna «Recibo ahora» y su barra; resumen en vivo, aviso en la barra y confirmación
     * con el diálogo compartido. También se abre sola al llegar con #recibir (la acción de la fila del listado).
     */
    function initRecepcion() {
        const recForm = document.getElementById('form-recepcionar');
        if (!recForm) {
            return;
        }

        const btnConfirmar = document.getElementById('btn-confirmar');
        const inputs = Array.from(document.querySelectorAll('.input-recepcion'));
        const summary = document.getElementById('recepcion-panel');
        const lblIngresar = document.getElementById('lbl-ingresar');
        const lblPendientes = document.getElementById('lbl-pendientes');
        const lblProductos = document.getElementById('lbl-productos-seleccionados');
        const feedback = document.getElementById('recepcionar-feedback');
        const feedbackIcon = document.getElementById('recepcionar-feedback-icon');
        const feedbackText = document.getElementById('recepcionar-feedback-text');
        const totalPendienteInicial = Number(summary?.dataset.totalPendiente || lblPendientes?.dataset.initial || 0);
        const MSG_LINEA_NO_ENTERA = 'La cantidad a recepcionar debe ser un número entero.';
        const MSG_NO_ENTERAS = 'Las cantidades a recepcionar deben ser números enteros.';
        let feedbackTimer = null;
        let avisandoNoEnteras = false;

        function setFeedback(message, variant) {
            if (!feedback || !feedbackText || !feedbackIcon) {
                return;
            }

            if (feedbackTimer) {
                window.clearTimeout(feedbackTimer);
                feedbackTimer = null;
            }

            avisandoNoEnteras = message === MSG_NO_ENTERAS;

            if (!message) {
                feedback.hidden = true;
                feedback.classList.add('hidden');
                feedback.removeAttribute('data-variant');
                feedbackText.textContent = '';
                return;
            }

            const safeVariant = variant === 'info' ? 'info' : 'error';
            feedback.hidden = false;
            feedback.classList.remove('hidden');
            feedback.dataset.variant = safeVariant;
            feedbackIcon.textContent = safeVariant === 'info' ? 'info' : 'error';
            feedbackText.textContent = message;

            if (safeVariant === 'info') {
                feedbackTimer = window.setTimeout(() => setFeedback('', ''), 3200);
            }
        }

        // Las cantidades son enteras. Lo que no lo es («9,5», o «9.» a medio escribir, que el navegador informa como badInput)
        // no se trunca ni se vuelve 0: queda como se escribió, inválido y fuera del total. Vacío es 0, como siempre.
        function cantidadTecleada(input) {
            if (input.validity.badInput) {
                return Number.NaN;
            }

            const texto = input.value.trim();
            if (texto === '') {
                return 0;
            }

            const valor = Number(texto);
            return Number.isInteger(valor) ? valor : Number.NaN;
        }

        // El mensaje propio reemplaza al genérico del navegador. La marca visible (aria-invalid, que validation-motion.css
        // ya pinta) y el vínculo con el aviso del panel aparecen al salir del campo o al intentar enviar, no mientras se escribe.
        function marcarLinea(input, entera, avisar) {
            input.setCustomValidity(entera ? '' : MSG_LINEA_NO_ENTERA);
            if (entera) {
                input.removeAttribute('aria-invalid');
                input.removeAttribute('aria-describedby');
            } else if (avisar || input.getAttribute('aria-invalid') === 'true') {
                input.setAttribute('aria-invalid', 'true');
                input.setAttribute('aria-describedby', 'recepcionar-feedback-text');
            }
        }

        function updateSummary(options = {}) {
            let totalIngresar = 0;
            let productosSeleccionados = 0;
            let clamped = false;
            let noEnteras = 0;
            let primeraNoEntera = null;

            inputs.forEach((input) => {
                const max = Number(input.getAttribute('max') || 0);
                let value = cantidadTecleada(input);

                marcarLinea(input, !Number.isNaN(value), options.showClampFeedback);
                if (Number.isNaN(value)) {
                    noEnteras += 1;
                    primeraNoEntera ??= input;
                    return;
                }

                if (value < 0) {
                    value = 0;
                    clamped = true;
                }

                if (value > max) {
                    value = max;
                    clamped = true;
                }

                if (Number.parseInt(input.value, 10) !== value) {
                    input.value = String(value);
                }

                totalIngresar += value;
                if (value > 0) {
                    productosSeleccionados += 1;
                }
            });

            const restante = Math.max(totalPendienteInicial - totalIngresar, 0);

            if (lblIngresar) lblIngresar.textContent = String(totalIngresar);
            if (lblPendientes) lblPendientes.textContent = String(restante);
            if (lblProductos) lblProductos.textContent = String(productosSeleccionados);

            // El botón no se deshabilita: sin unidades, al tocarlo se explica qué falta (feedback de la barra).
            if (btnConfirmar) {
                btnConfirmar.dataset.state = totalIngresar > 0 ? 'ready' : 'idle';
            }

            if (noEnteras > 0) {
                // Igual que el aviso de ajuste: al salir del campo o al intentar enviar; si ya está a la vista, se mantiene.
                if (options.showClampFeedback || avisandoNoEnteras) {
                    setFeedback(MSG_NO_ENTERAS, 'error');
                }
            } else {
                if (avisandoNoEnteras || (totalIngresar > 0 && feedback?.dataset.variant === 'error')) {
                    setFeedback('', '');
                }

                if (clamped && options.showClampFeedback) {
                    setFeedback('Se ajustó una cantidad al máximo pendiente permitido para ese producto.', 'info');
                } else if (!clamped && options.clearInfoFeedback && feedback?.dataset.variant === 'info') {
                    setFeedback('', '');
                }
            }

            return { totalIngresar, productosSeleccionados, restante, primeraNoEntera };
        }

        inputs.forEach((input) => {
            input.addEventListener('input', () => updateSummary());
            input.addEventListener('change', () => updateSummary({ showClampFeedback: true, clearInfoFeedback: true }));
            input.addEventListener('blur', () => updateSummary({ showClampFeedback: true, clearInfoFeedback: true }));
            // El navegador frena el envío de una cantidad no entera (validación nativa): el panel dice por qué.
            input.addEventListener('invalid', () => updateSummary({ showClampFeedback: true }));
        });

        recForm.addEventListener('submit', (event) => {
            if (confirmedSubmit || yaEnviando(recForm, event)) {
                return;
            }

            const { totalIngresar, productosSeleccionados, primeraNoEntera } = updateSummary({ showClampFeedback: true });

            event.preventDefault();

            // Sin validación nativa (formnovalidate, envío por script) tampoco sale una cantidad no entera.
            if (primeraNoEntera) {
                primeraNoEntera.focus();
                return;
            }

            if (totalIngresar <= 0) {
                setFeedback('Debés ingresar al menos una unidad para recepcionar.', 'error');
                inputs[0]?.focus();
                return;
            }

            setFeedback('', '');

            // La recepción mueve stock: el diálogo lo dice, como el panel.
            const unidades = totalIngresar === 1 ? '1 unidad' : `${totalIngresar} unidades`;
            const productos = productosSeleccionados === 1 ? '1 producto' : `${productosSeleccionados} productos`;
            window.TheBury.confirmAction(
                `Vas a sumar ${unidades} al stock de ${productos}. El stock cambia al confirmar.`,
                () => reenviarConfirmado(recForm),
                { title: 'Recibir mercadería', confirmLabel: 'Confirmar recepción', tone: 'primary' }
            );
        });

        // Modo recepción: la columna «Recibo ahora» y la barra se ven solo mientras se está recibiendo (ordencompra-module.css).
        const ficha = document.querySelector('[data-oc-ficha]');
        const abrir = document.getElementById('btn-recibir');
        const cerrar = document.getElementById('btn-cerrar-recepcion');
        const recibirTodo = document.getElementById('btn-recibir-todo');

        function abrirRecepcion() {
            if (!ficha) return;
            ficha.dataset.recibiendo = '';
            abrir?.setAttribute('aria-expanded', 'true');
            inputs[0]?.focus();
        }

        function cerrarRecepcion() {
            if (!ficha) return;
            inputs.forEach((input) => { input.value = '0'; });
            setFeedback('', '');
            updateSummary();
            delete ficha.dataset.recibiendo;
            abrir?.setAttribute('aria-expanded', 'false');
            abrir?.focus();
        }

        abrir?.addEventListener('click', abrirRecepcion);
        cerrar?.addEventListener('click', cerrarRecepcion);

        // Solo completa los campos con lo que falta de cada producto; el servidor valida igual al confirmar.
        recibirTodo?.addEventListener('click', () => {
            inputs.forEach((input) => { input.value = input.dataset.pendiente || input.getAttribute('max') || '0'; });
            updateSummary({ clearInfoFeedback: true });
            btnConfirmar?.focus();
        });

        updateSummary();

        if (window.location.hash === '#recibir') {
            abrirRecepcion();
        }
    }
})();
