/**
 * shared-ui.js — Shared UI utilities loaded on every page.
 * Exposes window.TheBury for use in all page scripts.
 */

window.TheBury = window.TheBury || {};

/**
 * Format a number as ARS currency (e.g. $ 1.234,56).
 */
TheBury.formatCurrency = (function () {
    // Un solo formateador: crearlo en cada llamada es caro y el cotizador formatea decenas de importes por render.
    var formato = new Intl.NumberFormat('es-AR', {
        style: 'currency',
        currency: 'ARS',
        minimumFractionDigits: 2
    });
    return function (value) {
        return formato.format(value || 0);
    };
})();

/**
 * Importe en dólares (es-AR) con dos decimales y espacio no separable: US$ 1.234,56. Para pantallas que no traen el texto ya formateado del servidor.
 */
TheBury.formatUsd = (function () {
    var formato = new Intl.NumberFormat('es-AR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    return function (value) {
        return 'US$\u00a0' + formato.format(Number(value) || 0);
    };
})();

/**
 * Total de una operación (.erp-total) en su moneda. En dólares, el importe en US$ va grande y los pesos pasan abajo, como lo que se factura;
 * en pesos (`usd` vacío) queda como siempre. Los dos importes los calcula el servidor: acá solo se decide cuál manda.
 * Marcado: [data-total-usd] y [data-total-pesos], este con [data-total-factura] adentro.
 */
TheBury.mostrarTotalUsd = function (total, usd) {
    const dolares = total?.querySelector('[data-total-usd]');
    const pesos = total?.querySelector('[data-total-pesos]');
    if (!dolares || !pesos) return;
    const enUsd = usd != null;
    dolares.textContent = enUsd ? TheBury.formatUsd(usd) : '';
    dolares.hidden = !enUsd;
    pesos.classList.toggle('erp-total__importe', !enUsd);
    pesos.classList.toggle('erp-total__otra', enUsd);
    pesos.querySelector('[data-total-factura]').hidden = !enUsd;
};

/**
 * Cuenta en renglones «concepto … importe» (.erp-cuenta). `nota` va debajo del concepto, en letra de apoyo; `resultado` destaca el renglón.
 */
TheBury.cuentaEnRenglones = function (renglones) {
    const lista = document.createElement('dl');
    lista.className = 'erp-datos erp-datos--renglones erp-cuenta';
    renglones.forEach(({ concepto, importe, nota, resultado }) => {
        const fila = document.createElement('div');
        if (resultado) fila.className = 'erp-cuenta__resultado';
        const dt = document.createElement('dt');
        dt.textContent = concepto;
        if (nota) {
            const apoyo = document.createElement('small');
            apoyo.textContent = nota;
            dt.append(' ', apoyo);
        }
        const dd = document.createElement('dd');
        dd.textContent = importe;
        fila.append(dt, dd);
        lista.append(fila);
    });
    return lista;
};

/**
 * Escape de HTML para armar markup con datos: sirve en texto y dentro de atributos entre comillas.
 */
TheBury.escapeHtml = function (value) {
    return String(value ?? '').replace(/[&<>"']/g, (c) =>
        ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
};

/**
 * Show/hide an element by toggling the `hidden` utility class.
 * Null-safe: no-op if `el` is null/undefined.
 */
TheBury.show = function (el) { el?.classList.remove('hidden'); };
TheBury.hide = function (el) { el?.classList.add('hidden'); };

/**
 * Cierre automático de los avisos de la página (`.toast-msg` y los elementos con id "toast-…").
 * Solo se cierran solos los de éxito e información: un error o una advertencia queda hasta que la persona lo cierra
 * con su botón «Cerrar» (decisión A-2 del rediseño de Inventario, 2026-12-27: a los 4-5 s no alcanzaba a leerlo).
 * @param {number} [delay=5000] ms before fade-out starts
 */
TheBury.esAvisoPersistente = function (el) {
    return el.matches('.alert-erp-error, .alert-erp-warning, [role="alert"]');
};

/** Agrega el botón «Cerrar» a un aviso persistente (una sola vez). */
TheBury.agregarCerrarAviso = function (el) {
    if (el.querySelector(':scope > [data-aviso-cerrar]')) return;
    var boton = document.createElement('button');
    boton.type = 'button';
    boton.className = 'alert-erp__cerrar';
    boton.setAttribute('data-aviso-cerrar', '');
    boton.setAttribute('aria-label', 'Cerrar aviso');
    var icono = document.createElement('span');
    icono.className = 'material-symbols-outlined';
    icono.setAttribute('aria-hidden', 'true');
    icono.textContent = 'close';
    boton.appendChild(icono);
    el.appendChild(boton);
};

document.addEventListener('click', function (e) {
    var boton = e.target instanceof Element ? e.target.closest('[data-aviso-cerrar]') : null;
    if (boton && boton.parentElement) boton.parentElement.remove();
});

TheBury.autoDismissToasts = function (delay) {
    delay = delay || 5000;
    document.querySelectorAll('.toast-msg, [id^="toast-"]').forEach(function (el) {
        if (TheBury.esAvisoPersistente(el)) {
            TheBury.agregarCerrarAviso(el);
            return;
        }
        if (el.dataset.avisoProgramado) return;
        el.dataset.avisoProgramado = 'true';
        setTimeout(function () {
            el.style.transition = 'opacity 0.5s ease, transform 0.4s ease';
            el.style.opacity = '0';
            el.style.transform = 'translateY(-8px)';
            setTimeout(function () {
                var h = el.offsetHeight;
                el.style.overflow = 'hidden';
                el.style.maxHeight = h + 'px';
                el.style.transition = 'max-height 0.3s ease, margin 0.3s ease, padding 0.3s ease';
                requestAnimationFrame(function () {
                    el.style.maxHeight = '0';
                    el.style.marginTop = '0';
                    el.style.marginBottom = '0';
                    el.style.paddingTop = '0';
                    el.style.paddingBottom = '0';
                });
                setTimeout(function () { el.remove(); }, 320);
            }, 500);
        }, delay);
    });
};

/**
 * Aviso flotante del evento `catalogo:toast` (detail: { message, type: 'success'|'error'|'warning' }).
 * Lo emiten los modales de Catálogo y también el panel de incidentes (ticket-panel.js, cargado en todo
 * el layout): por eso el listener vive acá y no en una pantalla. Antes estaba en catalogo-index.js y los
 * errores del panel no se veían fuera de Catálogo (P0-4). El mensaje va como texto, nunca como HTML.
 */
(function () {
    'use strict';
    if (TheBury._toastEventoRegistrado) return;
    TheBury._toastEventoRegistrado = true;

    var TIPOS = {
        success: { cls: 'alert-erp-success', icon: 'check_circle', role: 'status' },
        error:   { cls: 'alert-erp-error',   icon: 'error',        role: 'alert'  },
        warning: { cls: 'alert-erp-warning', icon: 'warning',      role: 'alert'  }
    };

    // Los avisos se apilan en una región fija, abajo a la derecha: guardar un producto bajo el costo emite el
    // éxito y la advertencia seguidos y, cada uno con su propia posición fija, se superponían. El id no empieza
    // con "toast-" para que autoDismissToasts no la descarte junto con los avisos.
    function region() {
        var r = document.getElementById('avisos-flotantes');
        if (!r) {
            r = document.createElement('div');
            r.id = 'avisos-flotantes';
            r.className = 'fixed bottom-4 right-4 z-[60] flex flex-col items-end gap-2';
            r.setAttribute('role', 'region');
            r.setAttribute('aria-label', 'Avisos');
            document.body.appendChild(r);
        }
        return r;
    }

    document.addEventListener('catalogo:toast', function (e) {
        var detail = e.detail || {};
        var v = TIPOS[detail.type] || TIPOS.success;

        var div = document.createElement('div');
        div.className = 'toast-msg alert-erp ' + v.cls + ' shadow-lg';
        div.setAttribute('role', v.role);
        var icono = document.createElement('span');
        icono.className = 'material-symbols-outlined';
        icono.textContent = v.icon;
        div.appendChild(icono);
        div.appendChild(document.createTextNode(detail.message || ''));
        region().appendChild(div);

        TheBury.autoDismissToasts(4000);
    });
})();

// ── Barra de acción fija (.erp-barra-accion): #main-content reserva su alto al desplazar ──
// erp-legible.css usa --erp-barra-alto en scroll-padding: el campo que recibe el foco, o el aviso al que se lleva la vista,
// queda por encima de la barra y no debajo (WCAG 2.4.11). El alto cambia con el ancho, el zoom y lo que la barra muestra.
(function () {
    'use strict';
    if (typeof ResizeObserver !== 'function' || typeof MutationObserver !== 'function') return;

    function iniciar() {
        var main = document.getElementById('main-content');
        if (!main) return;
        var vistas = new WeakSet();
        var pendiente = false;
        var medidas = new ResizeObserver(function () { medir(); });

        function medir() {
            var alto = 0;
            var techo = Infinity;
            main.querySelectorAll('.erp-barra-accion').forEach(function (barra) {
                if (!vistas.has(barra)) { vistas.add(barra); medidas.observe(barra); }
                // Una barra dentro de un <dialog> no tapa el contenido de la página.
                if (barra.closest('dialog') || !barra.getClientRects().length) return;
                var r = barra.getBoundingClientRect();
                alto = Math.max(alto, r.height);
                techo = Math.min(techo, r.top);
            });
            // Más el aire de abajo de la barra y un margen para que el campo no quede pegado a ella.
            if (alto) main.style.setProperty('--erp-barra-alto', Math.ceil(alto + 24) + 'px');
            else main.style.removeProperty('--erp-barra-alto');
            // Una pantalla que muestra la barra y enfoca un campo en el mismo momento (la recepción de una orden) lo enfoca antes
            // de esta medición: si quedó debajo de la barra, ahora que se conoce su alto se lo trae por encima.
            var foco = document.activeElement;
            if (!alto || !foco || foco === main || !main.contains(foco) || foco.closest('.erp-barra-accion')) return;
            if (foco.getBoundingClientRect().bottom > techo) foco.scrollIntoView({ block: 'nearest' });
        }

        medir();
        new MutationObserver(function () {
            if (pendiente) return;
            pendiente = true;
            window.requestAnimationFrame(function () { pendiente = false; medir(); });
        }).observe(main, { childList: true, subtree: true });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', iniciar); else iniciar();
})();

// ── Confirm modal (<dialog> nativo del partial _ConfirmModal en _Layout) ──
(function () {
    'use strict';

    // Por defecto la confirmación es de peligro (rojo lleno, 7:1). Una acción que no destruye nada puede pedir
    // options.tone = 'primary' para no entrenar al usuario a confirmar a ciegas.
    var DANGER_CLASS = 'btn-erp-danger btn-erp-danger--lleno';
    var PRIMARY_CLASS = 'btn-erp-primary';
    // Callback de la apertura vigente. Se consume una sola vez: una operación confirmada no se repite.
    var pending = null;

    function getModal() { return document.getElementById('confirmModal'); }

    window.openConfirmModal = function (bodyText, onConfirm, options) {
        var modal = getModal();
        if (!modal) return;

        var body = document.getElementById('confirmModalBody');
        if (bodyText && body) body.textContent = bodyText;

        // Título y rótulo del botón: opcionales, y se restauran en cada apertura para que un
        // llamador no herede los del anterior.
        var title = document.getElementById('confirmModalLabel');
        if (title) title.textContent = (options && options.title) || 'Confirmar acción';

        // Nota opcional (ej. observaciones al resolver una alerta): oculta por defecto,
        // así los llamadores existentes que no la piden no ven ningún cambio visual.
        var noteWrapper = document.getElementById('confirmModalNoteWrapper');
        var noteInput = document.getElementById('confirmModalNote');
        var showNote = !!(options && options.showNote);
        if (noteWrapper) noteWrapper.classList.toggle('hidden', !showNote);
        if (noteInput) {
            noteInput.value = '';
            noteInput.placeholder = (options && options.notePlaceholder) || 'Observaciones (opcional)...';
        }

        var actionBtn = document.getElementById('confirmModalAction');
        if (actionBtn) {
            actionBtn.className = (options && options.tone === 'primary') ? PRIMARY_CLASS : DANGER_CLASS;
            actionBtn.textContent = (options && options.confirmLabel) || 'Confirmar';
        }

        // Rótulo del botón que no hace nada (options.cancelLabel): cuando la acción misma es «cancelar algo», «Cancelar»
        // al lado de «Sí, cancelar…» es ambiguo. Se restaura en cada apertura.
        var cancelBtn = modal.querySelector('[data-confirm-modal-cancelar]');
        if (cancelBtn) cancelBtn.textContent = (options && options.cancelLabel) || 'Cancelar';

        pending = typeof onConfirm === 'function' ? { run: onConfirm, withNote: showNote } : null;

        if (!modal.open) modal.showModal();

        // El foco entra al diálogo: en la nota si se pide, y si no en "Cancelar" (opción segura).
        var initial = showNote ? noteInput : modal.querySelector('[data-confirm-modal-cancelar]');
        if (initial) initial.focus();
    };

    // close() devuelve el foco a quien abrió el diálogo.
    window.closeConfirmModal = function () {
        var modal = getModal();
        if (modal && modal.open) modal.close();
    };

    // Mientras está abierto, Esc y Tab son solo suyos: sin esto los modales que escuchan en document se
    // cerrarían o moverían el foco por debajo. No se cancela el evento: el navegador cierra y tabula igual.
    window.addEventListener('keydown', function (e) {
        var modal = getModal();
        if (modal && modal.open && (e.key === 'Escape' || e.key === 'Tab')) e.stopPropagation();
    }, true);

    document.addEventListener('DOMContentLoaded', function () {
        var modal = getModal();
        if (!modal) return;

        modal.addEventListener('click', function (e) {
            // El segundo click de un doble click sobre el botón que abrió el diálogo no puede responderlo.
            if (e.detail > 1) return;
            // Click en el fondo (el propio <dialog>) o en un botón de cierre.
            if (e.target === modal || e.target.closest('[data-confirm-modal-close]')) {
                window.closeConfirmModal();
                return;
            }
            if (!pending || !e.target.closest('#confirmModalAction')) return;

            var action = pending;
            pending = null;
            var noteInput = document.getElementById('confirmModalNote');
            var note = action.withNote && noteInput ? noteInput.value : '';
            // Cerrar antes de ejecutar: el callback puede mover el foco o abrir otra confirmación.
            window.closeConfirmModal();
            action.run(note);
        });
    });
})();

/**
 * Shared confirmation wrapper. Prefer this over calling the modal function directly.
 * Falls back to native confirm only if the shared modal is unavailable.
 */
TheBury.confirmAction = function (message, onConfirm, options) {
    if (typeof window.openConfirmModal === 'function' && document.getElementById('confirmModal')) {
        window.openConfirmModal(message, onConfirm, options);
        return;
    }

    if (window.confirm(message || '¿Estás seguro de que deseas continuar?')) {
        if (typeof onConfirm === 'function') {
            onConfirm();
        }
    }
};

/**
 * Same as confirmAction, but shows an optional note textarea and passes its
 * value (string, possibly empty) as the argument to onConfirm.
 */
TheBury.confirmActionWithNote = function (message, onConfirm, notePlaceholder) {
    if (typeof window.openConfirmModal === 'function' && document.getElementById('confirmModal')) {
        window.openConfirmModal(message, onConfirm, { showNote: true, notePlaceholder: notePlaceholder });
        return;
    }

    if (window.confirm(message || '¿Estás seguro de que deseas continuar?')) {
        if (typeof onConfirm === 'function') {
            onConfirm('');
        }
    }
};

/**
 * Anti doble envío opt-in: <form data-prevent-double-submit>. Para formularios que mueven dinero o stock
 * (caja, compras, tesorería, cuentas por pagar): un doble click o un Enter repetido antes de que llegue la
 * respuesta no puede registrar la operación dos veces. Corre en burbuja, después de jQuery Validate y de
 * data-confirm-message (csp-actions.js): si algún handler canceló el envío (validación, confirmación pendiente) no bloquea
 * nada; el bloqueo se aplica solo cuando el envío sigue adelante (incluido el reenvío tras confirmar).
 * Se libera al volver con el botón "atrás" (bfcache), cuando el navegador informa un cambio de conectividad
 * (offline/online: en WebKit un envío cortado por la red NO navega ni dispara pageshow y el botón quedaba bloqueado) y
 * como salvaguarda a los 20 s sin navegación. Liberar solo rehabilita el botón: nunca reenvía; con resultado desconocido
 * la decisión de reintentar queda en la persona (el servidor sigue siendo la autoridad frente a duplicados).
 */
(function () {
    'use strict';
    // form.elements incluye los botones externos asociados con form="id", que querySelectorAll no ve.
    function controles(form, selector) {
        return Array.from(form.elements).filter(function (el) { return el.matches(selector); });
    }
    function unlock(form) {
        delete form.dataset.submitting;
        form.removeAttribute('aria-busy');
        controles(form, '[data-submit-locked]').forEach(function (btn) {
            btn.disabled = false;
            btn.removeAttribute('data-submit-locked');
        });
    }
    document.addEventListener('submit', function (e) {
        var form = e.target;
        if (!(form instanceof HTMLFormElement) || !form.hasAttribute('data-prevent-double-submit')) return;
        if (form.dataset.submitting === '1') { e.preventDefault(); return; }
        if (e.defaultPrevented) return;
        form.dataset.submitting = '1';
        form.setAttribute('aria-busy', 'true');
        // Deshabilitar recién después: el submitter ya entró en los datos del formulario.
        window.setTimeout(function () {
            controles(form, 'button[type="submit"], input[type="submit"]').forEach(function (btn) {
                if (btn.disabled) return;
                btn.disabled = true;
                btn.setAttribute('data-submit-locked', 'true');
            });
        }, 0);
        window.setTimeout(function () { unlock(form); }, 20000);
    });
    // Corte o regreso de la red mientras un envío está pendiente: el navegador no navegó (si lo hubiera hecho, esta página
    // ya no existiría), así que el formulario puede volver a enviarse manualmente. No se reenvía nada automáticamente.
    function liberarPendientes() {
        document.querySelectorAll('form[data-prevent-double-submit][data-submitting="1"]').forEach(unlock);
    }
    window.addEventListener('offline', liberarPendientes);
    window.addEventListener('online', liberarPendientes);
    window.addEventListener('pageshow', function (e) {
        if (!e.persisted) return;
        document.querySelectorAll('form[data-prevent-double-submit]').forEach(unlock);
    });
})();

// ── Teclado de pestañas: <div role="tablist" data-tabs-teclado> ──
// Flechas, Inicio y Fin mueven el foco y activan con click(): cada pantalla conserva su propia lógica de activación.
// El tabindex itinerante sigue a aria-selected, también cuando la pestaña se cambia por código.
(function () {
    'use strict';
    document.querySelectorAll('[role="tablist"][data-tabs-teclado]').forEach(function (tablist) {
        var tabs = Array.from(tablist.querySelectorAll('[role="tab"]'));

        function sync() {
            var selected = tabs.find(function (tab) { return tab.getAttribute('aria-selected') === 'true'; }) || tabs[0];
            tabs.forEach(function (tab) { tab.tabIndex = tab === selected ? 0 : -1; });
        }

        tablist.addEventListener('keydown', function (e) {
            if (e.altKey || e.ctrlKey || e.metaKey) return;
            var i = tabs.indexOf(e.target);
            if (i < 0) return;
            var next = { ArrowRight: i + 1, ArrowLeft: i - 1, Home: 0, End: tabs.length - 1 }[e.key];
            if (next === undefined) return;
            e.preventDefault();
            var tab = tabs[(next + tabs.length) % tabs.length];
            tab.focus();
            tab.click();
        });

        new MutationObserver(sync).observe(tablist, { subtree: true, attributeFilter: ['aria-selected'] });
        sync();
    });
})();

/**
 * Diálogos nativos declarativos (.erp-dialogo, erp-legible.css):
 *   <button data-dialogo-abrir="id">       abre <dialog id="id"> con showModal()
 *   <button data-dialogo-cerrar>           cierra el diálogo que lo contiene
 *   <dialog data-dialogo-al-cargar>        se abre solo al cargar la página (enlaces directos a una acción)
 *   <dialog data-dialogo-volver="id">      al cerrarse sin que nadie lo haya abierto (al cargar o desde otro script), el foco va al
 *                                          elemento con ese id, en lugar de quedar en el cuerpo de la página
 * Foco inicial: el elemento con autofocus. Foco, Escape y retorno al botón los resuelve el navegador. No se cierran con un clic
 * afuera: se perdería lo escrito.
 */
(function () {
    'use strict';
    function abrir(dialogo) {
        if (dialogo instanceof HTMLDialogElement && !dialogo.open) dialogo.showModal();
    }
    document.addEventListener('click', function (e) {
        if (!(e.target instanceof Element)) return;
        var abre = e.target.closest('[data-dialogo-abrir]');
        if (abre) {
            abrir(document.getElementById(abre.getAttribute('data-dialogo-abrir')));
            return;
        }
        var cierra = e.target.closest('[data-dialogo-cerrar]');
        if (cierra && cierra.closest('dialog')) cierra.closest('dialog').close();
    });
    document.addEventListener('DOMContentLoaded', function () {
        // El navegador devuelve el foco a lo que lo tenía al abrir. Sin eso (se abrió al cargar), el foco sigue en el diálogo al
        // cerrarse y después cae al cuerpo de la página.
        document.querySelectorAll('dialog[data-dialogo-volver]').forEach(function (dialogo) {
            dialogo.addEventListener('close', function () {
                var destino = document.getElementById(dialogo.getAttribute('data-dialogo-volver'));
                var foco = document.activeElement;
                if (destino && (!foco || foco === document.body || dialogo.contains(foco))) destino.focus();
            });
        });
        abrir(document.querySelector('dialog[data-dialogo-al-cargar]'));
    });
})();

/**
 * TheBury.anclarPopover(popover, disparador: () => Element | null)
 * Ubica un popover (fixed) junto a su disparador: debajo y alineado a su borde derecho, arriba si no entra abajo, y apoyado en
 * el borde inferior de la ventana si no entra en ninguno de los dos lados. Se reubica al abrir, al cambiar el tamaño de la
 * ventana y al desplazar mientras está abierto. El anclaje por CSS todavía no está disponible en todos los navegadores.
 *
 * Un .erp-menu con su botón [popovertarget] no necesita llamarla: se ancla solo la primera vez que se abre. Sirve cuando un
 * mismo menú tiene varios disparadores.
 */
(function () {
    'use strict';
    var anclados = new WeakSet();

    TheBury.anclarPopover = function (popover, disparador) {
        anclados.add(popover);
        function ubicar() {
            var origen = disparador();
            if (!origen || !origen.isConnected) return;
            var r = origen.getBoundingClientRect();
            var alto = popover.offsetHeight;
            var ancho = popover.offsetWidth;
            var arriba = r.bottom + 4 + alto <= window.innerHeight ? r.bottom + 4
                : r.top - alto - 4 >= 8 ? r.top - alto - 4
                    : Math.max(8, window.innerHeight - alto - 8);
            popover.style.top = arriba + 'px';
            popover.style.left = Math.min(Math.max(8, r.right - ancho), window.innerWidth - ancho - 8) + 'px';
        }
        popover.addEventListener('toggle', function (e) {
            if (e.newState === 'open') ubicar();
        });
        window.addEventListener('resize', function () { if (popover.matches(':popover-open')) ubicar(); });
        window.addEventListener('scroll', function () { if (popover.matches(':popover-open')) ubicar(); }, true);
        return ubicar;
    };

    // Elegir una opción cierra el menú antes de que actúe: el foco vuelve al botón y el diálogo que se abra lo recuerda.
    document.addEventListener('click', function (e) {
        var opcion = e.target instanceof Element ? e.target.closest('.erp-menu__item') : null;
        var menu = opcion && opcion.closest('.erp-menu[popover]');
        if (menu && menu.matches(':popover-open')) menu.hidePopover();
    }, true);

    // Salir del menú con Tab lo cierra: no queda abierto tapando lo que sigue ni deja el foco en algo oculto. Se mira
    // después de que el foco se movió; un click afuera ya lo cierra el navegador (popover="auto").
    document.addEventListener('focusout', function (e) {
        var menu = e.target instanceof Element ? e.target.closest('.erp-menu[popover]') : null;
        if (!menu || !e.relatedTarget || menu.contains(e.relatedTarget)) return;
        window.setTimeout(function () {
            if (menu.matches(':popover-open') && !menu.contains(document.activeElement)) menu.hidePopover();
        }, 0);
    });

    // toggle no burbujea: se escucha en la fase de captura.
    document.addEventListener('toggle', function (e) {
        var menu = e.target;
        if (e.newState !== 'open' || !(menu instanceof HTMLElement) || !menu.matches('.erp-menu[popover]') || anclados.has(menu)) return;
        TheBury.anclarPopover(menu, function () {
            return document.querySelector('[popovertarget="' + CSS.escape(menu.id) + '"]');
        })();
    }, true);
})();

/**
 * Normalize a string for accent-insensitive search (NFD + lowercase).
 */
TheBury.normalizeText = function (value) {
    return (value || '').toString()
        .normalize('NFD')
        .replace(/[\u0300-\u036f]/g, '')
        .toLowerCase();
};

/**
 * TheBury.asegurarOpcion(select, valor)
 * Antes de asignar por código un valor guardado a un <select> de lista cerrada (por ejemplo la provincia de la lista oficial):
 * si ninguna opción tiene ese valor, agrega una al final para que el valor no se borre en silencio. Devuelve el select.
 */
TheBury.asegurarOpcion = function (select, valor) {
    var texto = valor == null ? '' : String(valor);
    if (!(select instanceof HTMLSelectElement) || texto === '') return select;
    var existe = Array.prototype.some.call(select.options, function (o) { return o.value === texto; });
    if (!existe) select.add(new Option(texto, texto));
    return select;
};
