/**
 * ordencompra-details.js - ficha de una orden de compra
 *
 * - Auto-dismiss del aviso de éxito; el error (#toast-error) queda a la vista
 * - Confirmación de los cambios de estado (la acción principal, «Marcar como confirmada» y «Marcar en tránsito» de «Más», y
 *   «Cancelar la orden», a la vista) con el diálogo compartido
 * - Imprimir (la hoja A4 la arma ordencompra-module.css con @media print)
 * - Recepción: «Recibir mercadería» abre la columna «Recibo ahora» y su barra; resumen en vivo y confirmación. Lo que no se
 *   puede recibir no se corrige solo: se avisa junto al campo y la confirmación espera (P-15). Esc sale de la recepción.
 */
(() => {
    // El error queda hasta que se cierra: autoDismissToasts (shared-ui.js) solo cierra los avisos de éxito.
    window.TheBury?.autoDismissToasts?.(4500);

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
     * «Recibir mercadería» muestra la columna «Recibo ahora» y su barra; resumen en vivo, aviso junto a cada campo y en la barra, y
     * confirmación con el diálogo compartido. También se abre sola al llegar con #recibir (la acción de la fila del listado).
     *
     * P-15: lo escrito nunca se reescribe (antes 15 sobre 10 pendientes quedaba en 10, −2 en 0 y al borrar aparecía «0»). Lo que no
     * se puede recibir queda como se escribió, fuera del total, con el aviso junto al campo al salir de él, y la confirmación espera
     * a que se corrija. La regla es la del servidor (OrdenCompraService.RecepcionarAsync): cantidades enteras, nunca más de lo que
     * falta; vacío o 0 es «nada de este producto».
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
        const MSG_SIN_UNIDADES = 'Debés ingresar al menos una unidad para recepcionar.';
        // La barra dice que hay cantidades para corregir: se mantiene al día mientras se corrigen y se va con la última.
        let avisandoLineas = false;

        // Los avisos de la barra son errores: quedan hasta que se corrige lo que explican (Catálogo A-2).
        function setFeedback(message) {
            if (!feedback || !feedbackText || !feedbackIcon) {
                return;
            }

            if (!message) {
                avisandoLineas = false;
                feedback.hidden = true;
                feedback.classList.add('hidden');
                feedback.removeAttribute('data-variant');
                feedbackText.textContent = '';
                return;
            }

            feedback.hidden = false;
            feedback.classList.remove('hidden');
            feedback.dataset.variant = 'error';
            feedbackIcon.textContent = 'error';
            feedbackText.textContent = message;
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

        function pendienteDe(input) {
            return Number(input.dataset.pendiente || input.getAttribute('max') || 0);
        }

        // Qué corregir, o '' si la cantidad se puede recibir.
        function problemaDe(input) {
            const valor = cantidadTecleada(input);
            if (Number.isNaN(valor)) {
                return MSG_LINEA_NO_ENTERA;
            }

            if (valor < 0) {
                return 'La cantidad no puede ser negativa. Si no llegó nada de este producto, dejá 0.';
            }

            const pendiente = pendienteDe(input);
            if (valor > pendiente) {
                const faltan = pendiente === 1 ? 'falta 1' : `faltan ${pendiente}`;
                return `De este producto ${faltan}: no se pueden recibir ${valor}. Escribí ${pendiente} o menos; lo que llegó de más no entra con esta orden.`;
            }

            return '';
        }

        function describir(input, id, agregar) {
            const ids = (input.getAttribute('aria-describedby') || '').split(/\s+/).filter((x) => x && x !== id);
            if (agregar) ids.push(id);
            if (ids.length) {
                input.setAttribute('aria-describedby', ids.join(' '));
            } else {
                input.removeAttribute('aria-describedby');
            }
        }

        // El párrafo de aviso de la línea (data-oc-error); sin él, el aviso de la barra.
        function destinoDe(input) {
            const error = input.dataset.ocError ? document.getElementById(input.dataset.ocError) : null;
            return { error, id: error ? error.id : 'recepcionar-feedback-text' };
        }

        // El mensaje propio reemplaza al genérico del navegador (setCustomValidity, siempre al día). La marca visible (aria-invalid,
        // que validation-motion.css pinta) y el aviso junto al campo aparecen al salir del campo o al intentar confirmar; mientras
        // se escribe solo se actualizan o se quitan (Modern Web Guidance, forms: no avisar en cada tecla).
        function marcarLinea(input, mostrar) {
            const mensaje = problemaDe(input);
            input.setCustomValidity(mensaje);

            const { error, id } = destinoDe(input);
            const aLaVista = input.getAttribute('aria-invalid') === 'true';
            if (!mensaje) {
                input.removeAttribute('aria-invalid');
                describir(input, id, false);
                if (error) error.textContent = '';
                return '';
            }

            if (mostrar || aLaVista) {
                input.setAttribute('aria-invalid', 'true');
                if (error && error.textContent !== mensaje) error.textContent = mensaje;
                describir(input, id, true);
            }

            return mensaje;
        }

        function mensajeBarra(marcadas) {
            if (marcadas.length > 1) {
                return `Corregí las ${marcadas.length} cantidades marcadas para poder confirmar la recepción.`;
            }

            const producto = marcadas[0].dataset.ocProducto;
            return producto
                ? `Corregí la cantidad de «${producto}» para poder confirmar la recepción.`
                : 'Corregí la cantidad marcada para poder confirmar la recepción.';
        }

        // options.mostrar: true (todas las líneas, al intentar confirmar) o el campo que se acaba de dejar.
        function updateSummary(options = {}) {
            let totalIngresar = 0;
            let productosSeleccionados = 0;
            const conProblema = [];

            inputs.forEach((input) => {
                if (marcarLinea(input, options.mostrar === true || options.mostrar === input)) {
                    conProblema.push(input);
                    return;
                }

                const value = cantidadTecleada(input);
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
                btnConfirmar.dataset.state = totalIngresar > 0 && !conProblema.length ? 'ready' : 'idle';
            }

            const marcadas = conProblema.filter((input) => input.getAttribute('aria-invalid') === 'true');
            if (marcadas.length) {
                if (options.mostrar || avisandoLineas) {
                    setFeedback(mensajeBarra(marcadas));
                    avisandoLineas = true;
                }
            } else if (avisandoLineas || (totalIngresar > 0 && feedback?.dataset.variant === 'error')) {
                setFeedback('');
            }

            return { totalIngresar, productosSeleccionados, restante, primeraConProblema: conProblema[0] || null };
        }

        // La validación del navegador frena la confirmación (min, max, entero): su globo se reemplaza por el aviso junto al campo, y
        // el foco va al primero que hay que corregir.
        let enfocando = false;
        function enfocarAlTerminar(input) {
            if (enfocando) return;
            enfocando = true;
            window.setTimeout(() => {
                enfocando = false;
                input.focus();
            }, 0);
        }

        inputs.forEach((input) => {
            input.addEventListener('input', () => updateSummary());
            input.addEventListener('change', () => updateSummary({ mostrar: input }));
            input.addEventListener('blur', () => updateSummary({ mostrar: input }));
            input.addEventListener('invalid', (event) => {
                event.preventDefault();
                updateSummary({ mostrar: true });
                enfocarAlTerminar(input);
            });
        });

        recForm.addEventListener('submit', (event) => {
            if (confirmedSubmit || yaEnviando(recForm, event)) {
                return;
            }

            const { totalIngresar, productosSeleccionados, primeraConProblema } = updateSummary({ mostrar: true });

            event.preventDefault();

            // Sin validación nativa (formnovalidate, envío por script) tampoco sale una cantidad que no se puede recibir.
            if (primeraConProblema) {
                primeraConProblema.focus();
                return;
            }

            if (totalIngresar <= 0) {
                setFeedback(MSG_SIN_UNIDADES);
                inputs[0]?.focus();
                return;
            }

            setFeedback('');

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
            updateSummary();
            setFeedback('');
            delete ficha.dataset.recibiendo;
            abrir?.setAttribute('aria-expanded', 'false');
            abrir?.focus();
        }

        // Lo escrito en «Recibo ahora», aunque haya que corregirlo: vacío y 0 no cuentan.
        function hayCantidadesEscritas() {
            return inputs.some((input) => input.validity.badInput || !['', '0'].includes(input.value.trim()));
        }

        abrir?.addEventListener('click', abrirRecepcion);
        cerrar?.addEventListener('click', cerrarRecepcion);

        // Esc sale de la recepción; con cantidades escritas, antes pregunta (se perderían). Con el diálogo compartido abierto, Esc es
        // suyo (shared-ui.js lo retiene); con el menú «Más» abierto, Esc solo cierra el menú.
        ficha?.addEventListener('keydown', (event) => {
            if (event.key !== 'Escape' || event.defaultPrevented || !('recibiendo' in ficha.dataset)) return;
            let menuAbierto = false;
            try {
                menuAbierto = !!ficha.querySelector('[popover]:popover-open');
            } catch {
                menuAbierto = false;
            }
            if (menuAbierto || event.target.closest?.('[popover]')) return;

            event.preventDefault();
            if (!hayCantidadesEscritas()) {
                cerrarRecepcion();
                return;
            }

            window.TheBury.confirmAction(
                'Las cantidades que escribiste en «Recibo ahora» todavía no se recibieron. Si cerrás, se borran y el stock no cambia.',
                cerrarRecepcion,
                { title: 'Cerrar sin recibir', confirmLabel: 'Cerrar sin recibir', cancelLabel: 'Seguir recibiendo' }
            );
        });

        // Solo completa los campos con lo que falta de cada producto; el servidor valida igual al confirmar.
        recibirTodo?.addEventListener('click', () => {
            inputs.forEach((input) => { input.value = input.dataset.pendiente || input.getAttribute('max') || '0'; });
            updateSummary();
            btnConfirmar?.focus();
        });

        updateSummary();

        if (window.location.hash === '#recibir') {
            abrirRecepcion();
        }
    }
})();
