/**
 * modal-form-base.js
 *
 * Base compartida de los paneles con formulario (drawers y modales chicos). Nació en Proveedor (proveedor-modal-base.js) y se
 * promovió el 2026-12-25 al sumarse Cliente.
 *
 * Expone:
 *   window.TheBury.capaModal(elemento, opciones)
 *     Lo que un <dialog> con showModal() da solo: al abrir deja inerte el resto de la página (atributo inert), Tab no sale
 *     de la capa y al cerrar el foco vuelve al disparador. No muestra ni oculta la capa: eso lo hace quien la usa.
 *     opciones.excluir: selector de piezas de <body> que deben seguir activas (p. ej. la lista de un buscador que se
 *     dibuja fuera del panel). Devuelve { abrir(disparador), cerrar(), abierta() }.
 *   window.TheBury.formularioModal(config)
 *     Panel con formulario: aviso de cambios sin guardar (foto del formulario al abrir), errores del servidor junto a cada campo
 *     y arriba los generales, botón de guardar bloqueado mientras se envía y recarga al guardar.
 *     Si config.modalId es un <dialog> (Proveedor, desde la tanda 6), se abre con showModal(): el fondo inerte, el foco contenido
 *     y su vuelta al botón que abrió el panel son los del navegador; Esc, el clic en el fondo y el cancel nativo piden el cierre.
 *     Si es otro elemento (un div con la clase hidden, los paneles de Cliente), la capa es capaModal.
 *     config: { modalId, formId, summaryId, listId, url?, submitSelector?, invalidClass?, fieldSelector?, busyLabel?,
 *               fallbackError?, discard?: { message, title, confirmLabel, cancelLabel }, excluir?, antesDeEnviar?,
 *               prepararEnvio?, mostrarCampos?, alAbrir?, alCerrar?, alEscape? }
 *   window.TheBury.createProveedorModal(config)
 *     formularioModal más lo propio de Proveedor (CUIT, filtros de categorías/marcas, Activo desmarcado, verbos del descarte).
 *     config: { modalId, formId, summaryId, listId, url }
 */
(() => {
    window.TheBury = window.TheBury || {};

    if (window.TheBury.createProveedorModal) {
        return;
    }

    const MSG_FORBIDDEN = 'No tenés permiso para esta acción.';
    const MSG_SESSION = 'Tu sesión venció. Recargá la página e iniciá sesión de nuevo.';
    const MSG_NETWORK = 'No se pudo conectar con el servidor. Revisá tu conexión e intentá de nuevo.';
    const MSG_DISCARD = 'Hay cambios sin guardar. Si cerrás ahora, se pierden.';
    const FOCUSABLE = 'a[href], button:not([disabled]), input:not([disabled]):not([type="hidden"]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';
    // Fuera de la capa pero nunca inertes: los <dialog> (el confirmador global se abre encima), lo que no se ve y la región
    // de avisos flotantes (un aviso dentro de algo inerte no se anuncia).
    // El globo y la capa de un recorrido de ayuda (erp-recorrido.js, Driver.js) tampoco: el recorrido sigue dentro del panel.
    const NUNCA_INERTE = 'dialog, script, style, template, link, [aria-live], #avisos-flotantes, .driver-popover, .driver-overlay';

    // Convierte una respuesta fetch en JSON o en un error con mensaje entendible.
    async function readJson(res) {
        if (res.status === 403) throw new Error(MSG_FORBIDDEN);
        const contentType = res.headers.get('content-type') || '';
        if (res.status === 401 || res.redirected || !contentType.includes('json')) throw new Error(MSG_SESSION);
        return res.json();
    }

    // La dirección (ruta, consulta y ancla) si es de este mismo sitio; si no, null. Sin la interfaz Origin, que todavía no es Baseline.
    function mismoSitio(direccion) {
        if (typeof direccion !== 'string' || direccion === '') return null;
        try {
            const url = new URL(direccion, window.location.href);
            if (url.origin === 'null' || url.origin !== window.location.origin) return null;
            return url.pathname + url.search + url.hash;
        } catch {
            return null;
        }
    }

    function describeFailure(error) {
        return error && error.message && error.message !== 'Failed to fetch' ? error.message : MSG_NETWORK;
    }

    function confirmDiscard(onConfirm, discard) {
        const ui = window.TheBury;
        const message = (discard && discard.message) || MSG_DISCARD;
        if (typeof ui.confirmAction === 'function') {
            // Por defecto los botones dicen qué pasa: «Salir sin guardar» o «Seguir editando» (no «Confirmar» y «Cancelar»,
            // que no dicen qué se confirma ni qué se cancela). Un llamador con sus propios textos los conserva.
            const options = discard && (discard.title || discard.confirmLabel)
                ? { title: discard.title, confirmLabel: discard.confirmLabel, cancelLabel: discard.cancelLabel }
                : { title: '¿Salir sin guardar?', confirmLabel: 'Salir sin guardar', cancelLabel: 'Seguir editando' };
            ui.confirmAction(message, onConfirm, options);
            return;
        }
        // Sin el confirmador global, confirm() nativo: nunca descartar sin preguntar.
        if (window.confirm(message)) onConfirm();
    }

    const valor = (opcion, ...args) => (typeof opcion === 'function' ? opcion(...args) : opcion);

    // ── Capa modal: foco de vuelta, fondo inerte y Tab contenido ──────────────────
    function capaModal(elemento, opciones = {}) {
        let disparador = null;
        let inertes = [];
        let abierta = false;

        // Todo lo que no es la capa ni la contiene queda inerte: los hermanos de la capa y de cada contenedor hasta <body>.
        function inertizarFondo() {
            inertes = [];
            for (let nodo = elemento; nodo.parentElement && nodo !== document.body; nodo = nodo.parentElement) {
                for (const hermano of nodo.parentElement.children) {
                    if (hermano === nodo || hermano.inert || hermano.matches(NUNCA_INERTE)) continue;
                    if (opciones.excluir && hermano.matches(opciones.excluir)) continue;
                    hermano.inert = true;
                    inertes.push(hermano);
                }
            }
        }

        function abrir(origen) {
            if (abierta) return;
            const activo = origen || document.activeElement;
            disparador = activo && activo !== document.body && !elemento.contains(activo) ? activo : null;
            abierta = true;
            inertizarFondo();
        }

        function cerrar() {
            if (!abierta) return;
            abierta = false;
            inertes.forEach(nodo => { nodo.inert = false; });
            inertes = [];
            const destino = disparador;
            disparador = null;
            if (destino && destino.isConnected && typeof destino.focus === 'function') destino.focus({ preventScroll: true });
        }

        // Con el confirmador compartido abierto, Tab no llega acá (shared-ui.js lo retiene).
        document.addEventListener('keydown', event => {
            if (!abierta || event.key !== 'Tab') return;
            const items = [...elemento.querySelectorAll(FOCUSABLE)].filter(el => el.getClientRects().length > 0);
            if (!items.length) {
                event.preventDefault();
                return;
            }
            const first = items[0];
            const last = items[items.length - 1];
            const active = document.activeElement;
            // En el globo de un recorrido de ayuda, Tab recorre sus botones (los retiene Driver.js).
            if (active && active.closest && active.closest('.driver-popover')) return;
            if (!elemento.contains(active)) {
                event.preventDefault();
                first.focus();
            } else if (event.shiftKey && active === first) {
                event.preventDefault();
                last.focus();
            } else if (!event.shiftKey && active === last) {
                event.preventDefault();
                first.focus();
            }
        });

        return { abrir, cerrar, abierta: () => abierta };
    }

    // ── Drawer con formulario ─────────────────────────────────────────────────────
    function formularioModal(config) {
        const modal = () => document.getElementById(config.modalId);
        const form = () => document.getElementById(config.formId);
        const summary = () => document.getElementById(config.summaryId);
        const errorList = () => document.getElementById(config.listId);
        const submitButton = () => modal()?.querySelector(config.submitSelector || '[data-proveedor-modal-action="submit"]');
        const invalidClass = config.invalidClass || 'prov-invalid';

        let capa = null;
        let snapshot = '';
        let busy = false;
        let reloading = false;
        let submitHtml = '';

        // Un <dialog> es su propia capa (showModal); otro elemento usa capaModal, como siempre.
        const esDialogo = () => typeof HTMLDialogElement !== 'undefined' && modal() instanceof HTMLDialogElement;
        const obtenerCapa = () => capa || (capa = modal() && !esDialogo() ? capaModal(modal(), { excluir: config.excluir }) : null);
        const isOpen = () => !!modal() && (esDialogo() ? modal().open : !modal().classList.contains('hidden'));
        const serialize = () => (form() ? new URLSearchParams(new FormData(form())).toString() : '');
        // Compara contra la foto tomada al abrir: escribir y volver al valor original no cuenta como cambio.
        const isDirty = () => !!form() && serialize() !== snapshot;

        function takeSnapshot() {
            snapshot = serialize();
        }

        function setBusy(value) {
            busy = value;
            const button = submitButton();
            if (!button) return;
            if (value) {
                submitHtml = button.innerHTML;
                button.textContent = valor(config.busyLabel) || 'Guardando…';
            } else if (submitHtml) {
                button.innerHTML = submitHtml;
                submitHtml = '';
            }
            button.disabled = value;
            button.setAttribute('aria-busy', value ? 'true' : 'false');
        }

        // Bloquea el guardado sin cambiar el texto del botón (p. ej. mientras se cargan los datos).
        function setLocked(value) {
            const button = submitButton();
            if (button) button.disabled = value;
        }

        // ── Errores ─────────────────────────────────────────────────────────────
        function labelText(input) {
            const label = (input.id && form().querySelector(`label[for="${CSS.escape(input.id)}"]`)) || input.closest('label');
            const text = label ? label.textContent : (input.getAttribute('aria-label') || input.name);
            return text.replace(/\*/g, '').replace(/\(opcional\)/i, '').replace(/\s+/g, ' ').trim();
        }

        // Dónde va el mensaje de un campo: el <p data-field-error> de su bloque o, en formularios de Razor con
        // asp-validation-for, el contenedor [data-valmsg-for] (el mismo donde jQuery Validate muestra los suyos).
        function fieldMessage(input) {
            const holder = input.closest(config.fieldSelector || '.prov-field');
            return (holder && holder.querySelector('[data-field-error]'))
                || (input.name ? form().querySelector(`[data-valmsg-for="${CSS.escape(input.name)}"]`) : null);
        }

        function setMessage(message, text) {
            message.textContent = text;
            if (message.hasAttribute('data-field-error')) {
                message.hidden = !text;
                return;
            }
            message.classList.toggle('field-validation-error', !!text);
            message.classList.toggle('field-validation-valid', !text);
        }

        function describedBy(input) {
            return (input.getAttribute('aria-describedby') || '').split(/\s+/).filter(Boolean);
        }

        function clearFieldError(input) {
            input.removeAttribute('data-error-servidor');
            input.removeAttribute('aria-invalid');
            input.classList.remove(invalidClass);
            const message = fieldMessage(input);
            if (!message) return;
            setMessage(message, '');
            if (message.id) {
                const ids = describedBy(input).filter(id => id !== message.id);
                if (ids.length) input.setAttribute('aria-describedby', ids.join(' '));
                else input.removeAttribute('aria-describedby');
            }
        }

        // data-error-servidor: el error vino del servidor y sigue hasta que la persona cambia el campo. Quien valida en el cliente
        // (jQuery Validate en cliente-modal.js) suma [data-error-servidor] a su ignore, para no borrarlo al salir del campo sin corregirlo.
        function markField(input, text) {
            input.setAttribute('data-error-servidor', '');
            input.setAttribute('aria-invalid', 'true');
            input.classList.add(invalidClass);
            const message = fieldMessage(input);
            if (!message) return;
            // jQuery Validate llama "<id>-error" al mensaje que pone adentro del contenedor: el contenedor usa otro id.
            message.id = message.id || `${input.id || input.name}-${message.hasAttribute('data-field-error') ? 'error' : 'servidor'}`;
            setMessage(message, text);
            const ids = describedBy(input);
            if (!ids.includes(message.id)) ids.push(message.id);
            input.setAttribute('aria-describedby', ids.join(' '));
        }

        function clearErrors() {
            if (summary()) summary().hidden = true;
            if (errorList()) errorList().innerHTML = '';
            if (form()) form().querySelectorAll('[aria-invalid="true"], [data-error-servidor]').forEach(clearFieldError);
        }

        // Varias reglas de un mismo campo pueden decir casi lo mismo ("…11 dígitos" / "…11 dígitos numéricos"):
        // se descarta el mensaje que es el comienzo de otro más específico.
        function distinctMessages(messages) {
            const unique = [...new Set(messages)];
            return unique.filter(m => !unique.some(o => o !== m && o.startsWith(m)));
        }

        // errors: { campo: [mensajes] } con "" para los generales (la forma de ProveedorController y ClienteController).
        // Una lista plana (respuesta anterior) se muestra entera arriba.
        function showErrors(errors) {
            clearErrors();
            const porCampo = Array.isArray(errors) ? { '': errors } : (errors || {});
            const items = [];

            Object.entries(porCampo).forEach(([field, allMessages]) => {
                const messages = distinctMessages([].concat(allMessages || []).filter(Boolean));
                if (!messages.length) return;
                const input = field ? form().querySelector(`[name="${CSS.escape(field)}"]:not([type="hidden"])`) : null;
                messages.forEach(text => items.push(input ? `${labelText(input)}: ${text}` : text));
                if (input) markField(input, messages.join(' '));
            });
            if (!items.length) items.push(valor(config.fallbackError) || 'No se pudo guardar.');

            items.forEach(text => {
                const li = document.createElement('li');
                li.textContent = text;
                errorList().appendChild(li);
            });
            summary().hidden = false;

            // El primero en el orden del formulario. Si está en otra solapa o paso, quien usa la base la muestra antes.
            const invalidos = [...form().querySelectorAll('[aria-invalid="true"]')];
            if (invalidos.length && config.mostrarCampos) config.mostrarCampos(invalidos);
            const firstInvalid = invalidos[0];
            (firstInvalid || summary()).focus({ preventScroll: false });
            if (!firstInvalid) summary().scrollIntoView({ block: 'nearest' });
        }

        // ── Abrir / cerrar ──────────────────────────────────────────────────────
        function focusFirst() {
            const first = form()?.querySelector('input:not([type="hidden"]):not([disabled]), select, textarea');
            if (first) first.focus({ preventScroll: true });
        }

        // origen: el botón que abrió el panel (si no se pasa, el elemento con foco). Un <dialog> devuelve el foco al elemento que lo
        // tenía al abrirse (el botón que se tocó): no hace falta pasarlo.
        function show(origen) {
            if (!modal()) return;
            if (esDialogo()) {
                // Sin bloquear el scroll de <body>: el diálogo y su fondo lo contienen (overscroll-behavior de .erp-dialogo).
                if (!modal().open) modal().showModal();
            } else {
                modal().classList.remove('hidden');
                document.body.style.overflow = 'hidden';
                obtenerCapa()?.abrir(origen);
            }
            if (config.alAbrir) config.alAbrir();
            requestAnimationFrame(focusFirst);
        }

        function hide() {
            if (!modal()) return;
            if (esDialogo()) {
                // alCerrar corre en el evento close: también cuando el navegador cierra solo (Esc sin cambios).
                if (modal().open) modal().close();
                return;
            }
            modal().classList.add('hidden');
            document.body.style.overflow = '';
            if (config.alCerrar) config.alCerrar();
            obtenerCapa()?.cerrar();
        }

        function requestClose() {
            if (!isOpen() || busy) return;
            if (isDirty()) {
                confirmDiscard(hide, config.discard);
                return;
            }
            hide();
        }

        // ── Guardar ─────────────────────────────────────────────────────────────
        async function submit() {
            if (busy || !form()) return;
            clearErrors();
            if (config.antesDeEnviar && config.antesDeEnviar() === false) return;

            const params = new URLSearchParams(new FormData(form()));
            if (config.prepararEnvio) config.prepararEnvio(params);

            setBusy(true);
            try {
                const res = await fetch(valor(config.url) || form().action, {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/x-www-form-urlencoded',
                        'X-Requested-With': 'XMLHttpRequest'
                    },
                    body: params.toString()
                });
                const data = await readJson(res);

                if (data.success) {
                    reloading = true;
                    takeSnapshot();
                    // El servidor puede decir adónde ir después de guardar (la ficha del proveedor recién creado, P-10 de
                    // Proveedores). Solo una dirección de este sitio: se lee con el mismo analizador que el navegador (que quita
                    // tabulaciones y saltos, así «/\t/otro» no se cuela como «//otro») y se compara el origen. Si no, se recarga.
                    const destino = mismoSitio(data.redirectUrl);
                    if (destino) window.location.assign(destino);
                    else window.location.reload();
                    return;
                }
                showErrors(data.errors || { '': [valor(config.fallbackError) || 'No se pudo guardar.'] });
            } catch (error) {
                showErrors({ '': [describeFailure(error)] });
            } finally {
                if (!reloading) setBusy(false);
            }
        }

        // ── Teclado: ESC pide cerrar (Tab lo contiene la capa o el <dialog>) ────
        // Con el confirmador compartido abierto ESC no llega acá (shared-ui.js lo retiene).
        // El pedido de cierre se difiere: abrir un <dialog> durante el mismo ESC lo cerraría enseguida.
        document.addEventListener('keydown', event => {
            if (event.key !== 'Escape' || !isOpen()) return;
            // En un <dialog>, solo el Esc de este panel: el de otra ventana abierta encima es de ella.
            const otroDialogo = esDialogo() && event.target instanceof Element ? event.target.closest('dialog') : null;
            if (otroDialogo && otroDialogo !== modal()) return;
            // Durante un recorrido de ayuda, Esc cierra el recorrido y deja el panel abierto con lo escrito.
            if (document.documentElement.hasAttribute('data-erp-recorrido')) return;
            if (config.alEscape && config.alEscape(event)) {
                // El Esc ya se usó (p. ej. borró un filtro): el <dialog> no se cierra con él.
                if (esDialogo()) event.preventDefault();
                return;
            }
            if (esDialogo()) {
                // Sin cambios ni un envío en curso, el <dialog> se cierra solo (cancel → close).
                if (!busy && !isDirty()) return;
                // Con cambios se pregunta acá y se cancela la tecla: el navegador puede no dejar cancelar su cierre (el cancel de abajo)
                // si Esc se repite sin otra interacción, y Esc, Esc en la pregunta y Esc otra vez cerraría el panel sin preguntar.
                event.preventDefault();
            }
            window.setTimeout(requestClose, 0);
        });

        // ── <dialog>: el cierre nativo y el clic en el fondo ────────────────────
        // El descarte de un panel con cambios sale del cancel (ERP-UI-STANDARD §10): lo que no pasa por el Esc de arriba, como el
        // gesto de volver del teléfono. Mientras se guarda, no se cierra. Si el navegador ya no deja cancelarlo, cierra igual.
        document.addEventListener('cancel', event => {
            if (!esDialogo() || event.target !== modal()) return;
            // Durante un recorrido de ayuda el panel sigue abierto con lo escrito (erp-recorrido.js también lo cancela).
            if (document.documentElement.hasAttribute('data-erp-recorrido')) {
                event.preventDefault();
                return;
            }
            if (!busy && !isDirty()) return;
            event.preventDefault();
            if (event.cancelable) requestClose();
        }, true);

        // close no burbujea: se escucha en captura. Corre también cuando el navegador cerró solo.
        document.addEventListener('close', event => {
            if (esDialogo() && event.target === modal() && config.alCerrar) config.alCerrar();
        }, true);

        // Tocar el fondo pide cerrar, como el fondo del panel de antes. Apretado y soltado afuera: un arrastre que termina en el fondo
        // (al elegir texto) no cierra. Se compara la posición: el <dialog> también es el destino de su propio relleno.
        let presionAfuera = false;
        const fueraDelPanel = event => {
            const r = modal().getBoundingClientRect();
            return event.clientX < r.left || event.clientX > r.right || event.clientY < r.top || event.clientY > r.bottom;
        };
        document.addEventListener('pointerdown', event => {
            presionAfuera = esDialogo() && isOpen() && event.target === modal() && fueraDelPanel(event);
        });
        document.addEventListener('pointerup', event => {
            const cerrar = presionAfuera && event.target === modal() && fueraDelPanel(event);
            presionAfuera = false;
            if (cerrar) requestClose();
        });

        // Al corregir un campo, su error deja de mostrarse.
        document.addEventListener('input', event => {
            if (!form() || !form().contains(event.target)) return;
            if (event.target.getAttribute
                && (event.target.getAttribute('aria-invalid') === 'true' || event.target.hasAttribute('data-error-servidor'))) {
                clearFieldError(event.target);
            }
        });

        return {
            show, hide, requestClose, submit, clearErrors, showErrors, takeSnapshot, isDirty, setBusy, setLocked,
            readJson, describeFailure, focusFirst, form, modal
        };
    }

    // ── Proveedor: formularioModal + CUIT, filtros de categorías/marcas y Activo ─
    function createProveedorModal(config) {
        const form = () => document.getElementById(config.formId);

        // ── Contadores de categorías/marcas marcadas ────────────────────────────
        function refreshCounts() {
            form().querySelectorAll('[data-prov-check-group]').forEach(group => {
                const total = group.querySelectorAll('input[type="checkbox"]:checked').length;
                const counter = group.closest('fieldset')?.querySelector('[data-prov-count]');
                if (counter) counter.textContent = total ? `· ${total} ${total === 1 ? 'seleccionada' : 'seleccionadas'}` : '';
            });
        }

        // ── Filtro de categorías/marcas: texto + "solo marcadas" (sin name: no viaja en el formulario) ──
        const normalize = text => text.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();

        function applyCheckFilter(fieldset) {
            const search = fieldset.querySelector('[data-prov-check-search]');
            const onlyChecked = fieldset.querySelector('[data-prov-check-only]');
            const list = fieldset.querySelector('[data-prov-check-group]');
            if (!search || !list) return;
            const term = normalize(search.value.trim());
            let visible = 0;
            list.querySelectorAll('.prov-check').forEach(label => {
                const matches = !term || normalize(label.textContent).includes(term);
                const keep = matches && (!onlyChecked.checked || label.querySelector('input').checked);
                label.hidden = !keep;
                if (keep) visible++;
            });
            const empty = fieldset.querySelector('[data-prov-check-empty]');
            if (empty) empty.hidden = visible > 0;
        }

        function resetCheckFilters() {
            form().querySelectorAll('fieldset').forEach(fieldset => {
                const search = fieldset.querySelector('[data-prov-check-search]');
                if (!search) return;
                search.value = '';
                fieldset.querySelector('[data-prov-check-only]').checked = false;
                applyCheckFilter(fieldset);
            });
        }

        const base = formularioModal(Object.assign({
            fallbackError: 'No se pudo guardar el proveedor.',
            // PRV-12: los botones dicen qué pasa, en la confirmación compartida.
            discard: {
                title: '¿Descartar los cambios?',
                message: 'Tenés cambios sin guardar en este proveedor. Si los descartás, se pierden.',
                confirmLabel: 'Descartar los cambios',
                cancelLabel: 'Seguir editando'
            },
            // Un checkbox desmarcado no viaja: sin esto, la casilla «Proveedor activo» de Editar no podría desactivarlo.
            // El alta manda Activo=true en un campo oculto (_ProveedorFormFields).
            prepararEnvio: params => { if (!params.has('Activo')) params.append('Activo', 'false'); },
            alAbrir: () => {
                refreshCounts();
                resetCheckFilters();
            },
            alEscape: event => {
                // En el filtro de categorías/marcas, el primer ESC borra el texto en vez de cerrar el drawer.
                const target = event.target;
                if (target && target.matches && target.matches('[data-prov-check-search]') && target.value) {
                    target.value = '';
                    applyCheckFilter(target.closest('fieldset'));
                    return true;
                }
                // El primer ESC cierra la lista de productos del buscador, no el panel (el buscador ya lo retiene).
                return !!form()?.querySelector('.picker-dropdown:not([hidden])');
            }
        }, config));

        document.addEventListener('change', event => {
            if (!form() || !form().contains(event.target)) return;
            if (event.target.matches('[data-prov-check-only]')) {
                applyCheckFilter(event.target.closest('fieldset'));
                return;
            }
            if (event.target.type === 'checkbox') refreshCounts();
        });

        document.addEventListener('input', event => {
            if (form() && form().contains(event.target) && event.target.matches('[data-prov-check-search]')) {
                applyCheckFilter(event.target.closest('fieldset'));
            }
        });

        // El CUIT se muestra como 30-12345678-9 en todo el sistema: se acepta pegado con guiones o espacios
        // y se guarda solo con dígitos (maxlength=11 cortaría el texto pegado antes de poder limpiarlo).
        const onlyDigits = text => text.replace(/\D/g, '');
        document.addEventListener('paste', event => {
            const target = event.target;
            if (!form() || !form().contains(target) || target.name !== 'Cuit') return;
            event.preventDefault();
            const pasted = onlyDigits((event.clipboardData || window.clipboardData).getData('text'));
            const start = target.selectionStart ?? target.value.length;
            const end = target.selectionEnd ?? target.value.length;
            target.value = (target.value.slice(0, start) + pasted + target.value.slice(end)).slice(0, 11);
            target.dispatchEvent(new Event('input', { bubbles: true }));
        });
        document.addEventListener('input', event => {
            const target = event.target;
            if (form() && form().contains(target) && target.name === 'Cuit') {
                if (/\D/.test(target.value)) target.value = onlyDigits(target.value);
                refreshCuitAdvice(target);
            }
        });

        // Aviso anticipado: el servidor rechaza un CUIT nuevo o modificado cuyo dígito verificador no coincide (casi
        // seguro es un error de tipeo). Un CUIT antiguo que no se toca se puede seguir guardando.
        // El aviso dice qué número cambiar: «dígito verificador» no le dice a nadie que es el último, y como el campo
        // admite 11, un 7 escrito al final sin borrar el 1 no entra.
        const CUIT_WEIGHTS = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];
        function cuitVerifier(digits) {
            const sum = CUIT_WEIGHTS.reduce((acc, w, i) => acc + w * Number(digits[i]), 0);
            const check = 11 - (sum % 11);
            return check === 11 ? 0 : check === 10 ? 9 : check;
        }

        function cuitAdvice(digits) {
            const faltan = 11 - digits.length;
            if (digits.length > 0 && faltan > 0) {
                return { text: faltan === 1 ? 'Falta 1 número: son 11, sin guiones.' : `Faltan ${faltan} números: son 11, sin guiones.`, warn: false };
            }
            if (digits.length !== 11) return null;
            const expected = cuitVerifier(digits);
            // Si volviera a «11 dígitos, sin guiones.», se leería como un error justo después de corregirlo.
            if (expected === Number(digits[10])) return { text: 'CUIT completo.', warn: false };
            return {
                text: `Con esos 10 primeros números, el último tendría que ser ${expected} y no ${digits[10]}. Revisá que el CUIT esté bien escrito.`,
                warn: true
            };
        }

        function refreshCuitAdvice(input) {
            const hint = document.getElementById(`${input.id}-hint`);
            if (!hint) return;
            if (!hint.dataset.defaultText) hint.dataset.defaultText = hint.textContent;
            const advice = cuitAdvice(onlyDigits(input.value));
            hint.textContent = advice ? advice.text : hint.dataset.defaultText;
            hint.classList.toggle('prov-hint--warn', advice?.warn === true);
        }

        return Object.assign(base, { refreshCounts, refreshCuitAdvice });
    }

    window.TheBury.capaModal = capaModal;
    window.TheBury.formularioModal = formularioModal;
    window.TheBury.createProveedorModal = createProveedorModal;
})();
