/**
 * producto-unidades.js
 * Pantalla «Unidades físicas» de un producto (Views/Producto/Unidades.cshtml): solapas Ver, Agregar, Conciliar y
 * Trazabilidad según la dirección, el diálogo «Gestionar unidad» y el filtro de disponibilidad. Estaba en línea en la vista
 * (rediseño de Inventario, S-14). window.puOpenManage y window.puDispoChange los llama csp-actions.js (data-fn).
 */
(function () {
    'use strict';

    // ============================================================
    // TABS
    // ============================================================
    var panelByHash = {
        'ver':                        'ver',
        'agregar':                    'agregar',
        'conciliar':                  'conciliar',
        'trazabilidad':               'trazabilidad',
        'listado-unidades':           'ver',
        'form-carga-masiva-unidades': 'agregar',
        'adjust-panel':               'conciliar'
    };

    var tablist = document.querySelector('[role="tablist"][aria-label="Modos de unidades"]');
    if (!tablist) return;
    var tabs   = Array.from(tablist.querySelectorAll('[role="tab"][data-tab-target]'));
    var panels = Array.from(document.querySelectorAll('[data-tab-panel]'));

    function normalizeHash(hash) {
        return (hash || '').replace(/^#/, '');
    }

    function panelIdFromHash(hash) {
        var requested = normalizeHash(hash);
        return panelByHash[requested] || 'ver';
    }

    function setActivePanel(panelId) {
        panels.forEach(function (panel) {
            panel.hidden = panel.getAttribute('data-tab-panel') !== panelId;
        });
        tabs.forEach(function (tab) {
            var selected = tab.getAttribute('data-tab-target') === panelId;
            tab.setAttribute('aria-selected', selected ? 'true' : 'false');
            tab.setAttribute('tabindex', selected ? '0' : '-1');
        });
    }

    function updateHash(hash) {
        if (!hash || location.hash === hash) return;
        history.replaceState(null, '', hash);
    }

    function activateFromHash(hash, shouldUpdateHash) {
        var targetPanelId = panelIdFromHash(hash);
        setActivePanel(targetPanelId);
        if (shouldUpdateHash) updateHash(hash || '#' + targetPanelId);
    }

    activateFromHash(location.hash, false);

    tabs.forEach(function (tab) {
        tab.addEventListener('click', function () {
            activateFromHash('#' + tab.getAttribute('data-tab-target'), true);
        });
        tab.addEventListener('keydown', function (event) {
            if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
            event.preventDefault();
            var idx = tabs.indexOf(tab);
            var dir = event.key === 'ArrowRight' ? 1 : -1;
            var next = tabs[(idx + dir + tabs.length) % tabs.length];
            next.focus();
            activateFromHash('#' + next.getAttribute('data-tab-target'), true);
        });
    });

    document.addEventListener('click', function (event) {
        var link = event.target.closest('a[href^="#"]');
        if (!link) return;
        var hash = link.getAttribute('href');
        if (!panelByHash[normalizeHash(hash)]) return;
        event.preventDefault();
        activateFromHash(hash, true);
    });

    window.addEventListener('hashchange', function () {
        activateFromHash(location.hash, false);
    });

    window.activateTab = function (name) {
        activateFromHash('#' + name, true);
        window.scrollTo({ top: 0, behavior: 'smooth' });
    };

    // ============================================================
    // GESTIONAR UNIDAD
    // ============================================================
    var dialogo = document.getElementById('modal-manage');
    var formulario = document.getElementById('manage-form');
    var accion = document.getElementById('manage-action');
    var destino = document.getElementById('manage-destino');
    var motivo = document.getElementById('manage-motivo');
    var confirmar = document.getElementById('manage-confirm-btn');
    var unidadActual = null;

    var SIN_KARDEX = 'No ajusta el stock del producto ni registra un movimiento de stock: si corresponde, conciliá el stock después.';
    var ACCIONES = {
        reintegrar: { boton: 'Reintegrar a stock', tono: 'inv-btn--primary', efectos: ['La unidad vuelve a estado «En stock».'] },
        baja: { boton: 'Dar de baja', tono: 'inv-btn--danger', efectos: ['La unidad queda dada de baja y no se puede vender.', SIN_KARDEX] },
        faltante: { boton: 'Marcar faltante', tono: 'inv-btn--danger', efectos: ['La unidad queda como faltante y no se puede vender.', SIN_KARDEX] },
        reparacion: { boton: 'Finalizar reparación', tono: 'inv-btn--primary', efectos: ['La reparación se cierra y la unidad pasa al destino elegido.'] }
    };

    function pintarAccion() {
        var cfg = ACCIONES[accion.value];
        document.getElementById('manage-destino-wrap').hidden = accion.value !== 'reparacion';
        var lista = document.getElementById('manage-consecuencias');
        lista.innerHTML = '';
        lista.hidden = !cfg;
        (cfg ? cfg.efectos : []).forEach(function (texto) {
            var li = document.createElement('li');
            li.textContent = texto;
            lista.appendChild(li);
        });
        confirmar.textContent = cfg ? cfg.boton : 'Confirmar';
        confirmar.className = 'inv-btn ' + (cfg ? cfg.tono : 'inv-btn--primary');
    }

    function marcar(campo, idError, invalido) {
        var error = document.getElementById(idError);
        error.hidden = !invalido;
        if (invalido) {
            campo.setAttribute('aria-invalid', 'true');
            campo.setAttribute('aria-describedby', idError);
        } else {
            campo.removeAttribute('aria-invalid');
            campo.removeAttribute('aria-describedby');
        }
        return invalido;
    }

    var panel = window.InvUI.panelFormulario(dialogo, { cierres: '[data-manage-close]' });

    window.puOpenManage = function (unidadId, code, serial, stateLabel, chipClass, actions) {
        unidadActual = unidadId;
        formulario.reset();
        document.getElementById('manage-code').textContent = code;
        document.getElementById('manage-serial').textContent = serial;
        document.getElementById('manage-current-state').textContent = stateLabel;
        accion.innerHTML = '';
        [{ value: '', label: 'Elegí una acción' }].concat(actions).forEach(function (a) {
            var opcion = document.createElement('option');
            opcion.value = a.value;
            opcion.textContent = a.label;
            accion.appendChild(opcion);
        });
        marcar(accion, 'manage-action-error', false);
        marcar(destino, 'manage-destino-error', false);
        marcar(motivo, 'manage-motivo-error', false);
        pintarAccion();
        panel.abrir();
        accion.focus();
    };

    accion.addEventListener('change', function () { marcar(accion, 'manage-action-error', false); pintarAccion(); });
    destino.addEventListener('change', function () { marcar(destino, 'manage-destino-error', false); });
    motivo.addEventListener('input', function () { if (motivo.value.trim()) marcar(motivo, 'manage-motivo-error', false); });

    formulario.addEventListener('submit', function (e) {
        e.preventDefault();
        var invalidos = [
            marcar(accion, 'manage-action-error', !accion.value) && accion,
            marcar(destino, 'manage-destino-error', accion.value === 'reparacion' && !destino.value) && destino,
            marcar(motivo, 'manage-motivo-error', !motivo.value.trim()) && motivo
        ].filter(Boolean);
        if (invalidos.length) { invalidos[0].focus(); return; }

        var real = document.getElementById('rmf-' + accion.value + '-' + unidadActual);
        if (!real) return;
        real.querySelector('[name="Motivo"]').value = motivo.value.trim();
        if (accion.value === 'reparacion') real.querySelector('[name="EstadoDestino"]').value = destino.value;
        confirmar.disabled = true;
        real.submit();
    });

    // ============================================================
    // FILTROS: radio disponibilidad <-> checkboxes backend
    // ============================================================
    window.puDispoChange = function (selected) {
        var cbDispo   = document.getElementById('filter-soloDisponibles');
        var cbVendidas = document.getElementById('filter-soloVendidas');
        if (!cbDispo || !cbVendidas) return;
        cbDispo.disabled    = (selected !== 'disponibles');
        cbDispo.checked     = (selected === 'disponibles');
        cbVendidas.disabled = (selected !== 'vendidas');
        cbVendidas.checked  = (selected === 'vendidas');
    };

}());
