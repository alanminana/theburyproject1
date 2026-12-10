/*
 * csp-actions.js — acciones declarativas por data-* que reemplazan los handlers inline (onclick=, onsubmit=, …),
 * para poder servir una Content-Security-Policy sin 'unsafe-inline' en script-src-attr (D-05).
 * Sin eval ni new Function: solo llama funciones globales existentes por nombre. La autorización sigue en el servidor.
 *
 *  data-action="print | history-back | stop | remove-closest | click-id | toggle-hide | submit-closest-form | call | call-self"
 *  data-confirm="mensaje"            en <form> (submit) o en botón/enlace (click): pide confirmación con el diálogo
 *                                    global (shared-ui.js) y recién al aceptar sigue; si se cancela no se ejecuta nada.
 *  data-confirm-message="mensaje"    solo en <form>: lo mismo (nombre usado por documentos, caja y compras).
 *                                    Opcionales en ambos: data-confirm-title, data-confirm-label, data-confirm-tone="primary".
 *  data-submit-fn="nombreFn"         en <form>: fn(form) === false cancela el envío.
 *  data-input-fn / data-change-fn    en inputs/selects: llama fn() en input / change.
 *  data-key-fn + data-keys="Enter, " en cualquier elemento: llama fn(args) ante esas teclas (previene el default).
 *  data-fn + data-args='[...]'       argumentos JSON; el literal "$el" se reemplaza por el elemento.
 */
(function () {
    'use strict';

    function args(el) {
        var raw = el.getAttribute('data-args');
        if (!raw) return [];
        try {
            var list = JSON.parse(raw);
            return Array.isArray(list) ? list.map(function (a) { return a === '$el' ? el : a; }) : [];
        } catch (e) { return []; }
    }

    // Lista cerrada: solo estas funciones globales pueden invocarse por data-*. Evita que HTML inyectado llame a
    // cualquier global (fetch, eval, ...). Al migrar un handler nuevo hay que agregar su función aquí (lo exige un test).
    var PERMITIDAS = [
        'activateTab', 'closeModal', 'documentoClienteAbrirModal', 'documentoClienteCerrarModal', 'puDispoChange', 'puOpenManage',
        'setMonto', 'toggleVendorDetail', 'stepRow'
    ];

    function callFn(el, name, extra) {
        var fn = name && PERMITIDAS.indexOf(name) !== -1 ? window[name] : null;
        if (typeof fn !== 'function') return undefined;
        return fn.apply(window, extra || args(el));
    }

    var downTarget = null;
    document.addEventListener('mousedown', function (ev) { downTarget = ev.target; }, true);

    function run(el, ev) {
        var action = el.getAttribute('data-action');
        switch (action) {
            case 'print': window.print(); break;
            case 'history-back': ev.preventDefault(); history.back(); break;
            case 'stop': return 'stop';
            case 'remove-closest':
                var c = el.closest(el.getAttribute('data-target') || 'div');
                if (c) c.remove();
                break;
            case 'click-id':
                var t = document.getElementById(el.getAttribute('data-target-id'));
                if (t) t.click();
                break;
            case 'toggle-hide':
                var a = document.getElementById(el.getAttribute('data-toggle'));
                var b = document.getElementById(el.getAttribute('data-hide'));
                if (a) a.classList.toggle('hidden');
                if (b) b.classList.add('hidden');
                break;
            case 'submit-closest-form':
                var row = el.closest(el.getAttribute('data-closest') || 'tr');
                var f = row && row.querySelector(el.getAttribute('data-form'));
                if (f && f.requestSubmit) f.requestSubmit();
                break;
            case 'call': callFn(el, el.getAttribute('data-fn')); break;
            case 'call-self':
                // Solo si el gesto empezó y terminó en el propio elemento (seleccionar texto dentro y soltar fuera no debe cerrar).
                if (ev.target === el && (downTarget === null || downTarget === el)) callFn(el, el.getAttribute('data-fn'));
                break;
        }
        if (el.hasAttribute('data-stop')) return 'stop';
        return undefined;
    }

    // ── Confirmación previa ──
    // Único interceptor de data-confirm / data-confirm-message. Corre en captura y se carga antes que el resto de los
    // scripts: mientras no se confirme, ningún otro listener ve el click o el envío. Al aceptar se repite el gesto
    // (click() o requestSubmit() con el mismo botón), así validaciones y controles corren una sola vez.
    var aprobado = null; // Elemento cuya repetición está en curso. Dura solo el dispatch (sincrónico).

    function repetir(el, accion) {
        aprobado = el;
        try { accion(); } finally { aprobado = null; }
    }

    // true: el evento original sigue. false: quedó cancelado (por el usuario o a la espera del diálogo).
    function confirmar(ev, el, mensaje, accion) {
        var ui = window.TheBury;
        var dialogo = ui && typeof ui.confirmAction === 'function' && document.getElementById('confirmModal');
        // Sin diálogo global (layout propio o script que no cargó): confirm() nativo; nunca ejecutar sin preguntar.
        if (!dialogo && window.confirm(mensaje)) return true;
        ev.preventDefault();
        ev.stopImmediatePropagation();
        if (dialogo) {
            ui.confirmAction(mensaje, function () { repetir(el, accion); }, {
                title: el.getAttribute('data-confirm-title') || undefined,
                confirmLabel: el.getAttribute('data-confirm-label') || undefined,
                tone: el.getAttribute('data-confirm-tone') || undefined
            });
        }
        return false;
    }

    document.addEventListener('click', function (ev) {
        var el = ev.target.closest ? ev.target.closest('[data-confirm]:not(form)') : null;
        if (!el || el === aprobado) return;
        var mensaje = el.getAttribute('data-confirm');
        if (!mensaje) return;
        confirmar(ev, el, mensaje, function () {
            downTarget = null; // el último mousedown fue en el diálogo, no sobre el elemento (ver call-self)
            el.click();
        });
    }, true);

    document.addEventListener('submit', function (ev) {
        var form = ev.target;
        if (!form || !form.getAttribute) return;
        var mensaje = form.getAttribute('data-confirm') ||
            (form.hasAttribute('data-confirm-message')
                ? form.getAttribute('data-confirm-message') || '¿Estás seguro de que deseas continuar?'
                : '');
        if (mensaje && form !== aprobado) {
            var enviador = ev.submitter || undefined;
            // requestSubmit (no submit()): conserva name/value y form* del botón y respeta la validación HTML.
            if (!confirmar(ev, form, mensaje, function () { form.requestSubmit(enviador); })) return;
        }
        var fnName = form.getAttribute('data-submit-fn');
        if (fnName && callFn(form, fnName, [form]) === false) {
            ev.preventDefault();
            ev.stopImmediatePropagation();
        }
    }, true);

    // Acciones por click: de adentro hacia afuera, igual que la propagación de un onclick inline.
    document.addEventListener('click', function (ev) {
        var el = ev.target.closest ? ev.target.closest('[data-action]') : null;
        while (el) {
            if (run(el, ev) === 'stop') { downTarget = null; ev.stopPropagation(); return; }
            el = el.parentElement ? el.parentElement.closest('[data-action]') : null;
        }
        downTarget = null;
    });

    document.addEventListener('input', function (ev) {
        var el = ev.target.closest ? ev.target.closest('[data-input-fn]') : null;
        if (el) callFn(el, el.getAttribute('data-input-fn'));
    });

    document.addEventListener('change', function (ev) {
        var el = ev.target.closest ? ev.target.closest('[data-change-fn]') : null;
        if (el) callFn(el, el.getAttribute('data-change-fn'));
        var op = ev.target.closest ? ev.target.closest('[data-change-next-opacity]') : null;
        if (op && op.nextElementSibling) op.nextElementSibling.style.opacity = op.checked ? '1' : '0';
    });

    document.addEventListener('keydown', function (ev) {
        var el = ev.target.closest ? ev.target.closest('[data-key-fn]') : null;
        if (!el) return;
        var keys = (el.getAttribute('data-keys') || 'Enter').split(',');
        if (keys.indexOf(ev.key) === -1) return;
        ev.preventDefault();
        callFn(el, el.getAttribute('data-key-fn'));
    });
})();
